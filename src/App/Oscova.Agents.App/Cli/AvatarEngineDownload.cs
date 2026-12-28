using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Oscova.Agents.Infrastructure.Updates;
using Oscova.Agents.Core.ApiContracts.Updates;

namespace Oscova.Agents.App.Cli;

/// <summary>Downloads and verifies the published Avatar Engine ZIP before installation.</summary>
public sealed class AvatarEngineDownload(IHttpClientFactory httpClientFactory, TimeProvider timeProvider)
{
    internal const string ClientName = "avatar-download";
    private const string DownloadUrl = "https://oscova.ai/api/downloads/avatar-engine";
    private readonly Uri? _testSource = UpdateTestSources.GetAvatarSource();
    private string ReleaseUrl => _testSource?.AbsoluteUri ?? DownloadUrl;
    private const string R2HostSuffix = ".r2.cloudflarestorage.com";
    private const int BufferSize = 81_920;
    private static readonly TimeSpan HeaderTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    /// <summary>Downloads and verifies the published ZIP. A stopped download stays in the folder, and the next call for the same release continues it.</summary>
    public async Task<(AvatarReleaseIdentity Release, string ArchivePath)> DownloadAsync(
        string directory,
        Action<AvatarDownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(ClientName);
        string? archivePath = null;
        ReleaseIdentity? pinnedRelease = null;
        var consecutiveForbidden = 0;

        while (true)
        {
            try
            {
                using var redirect = await SendHeadersAsync(
                    client,
                    new HttpRequestMessage(HttpMethod.Get, ReleaseUrl),
                    "The Avatar Engine download service",
                    cancellationToken).ConfigureAwait(false);
                var (release, signedUrl) = ReadRelease(redirect);
                if (pinnedRelease?.Matches(release) == false)
                {
                    throw new CliExitException(1, "The Avatar Engine release changed. Run the installation again.");
                }

                pinnedRelease ??= release;
                archivePath ??= SelectArchive(directory, pinnedRelease);
                var offset = GetPartialLength(archivePath);
                progress?.Invoke(new AvatarDownloadProgress(offset, pinnedRelease.SizeBytes));
                if (offset < pinnedRelease.SizeBytes)
                {
                    CheckFreeSpace(archivePath, pinnedRelease.SizeBytes - offset);
                    await DownloadAttemptAsync(
                        client,
                        signedUrl,
                        pinnedRelease,
                        archivePath,
                        offset,
                        () => consecutiveForbidden = 0,
                        progress,
                        cancellationToken).ConfigureAwait(false);
                }

                progress?.Invoke(new(pinnedRelease.SizeBytes, pinnedRelease.SizeBytes, Message: "Verifying"));
                await VerifyAsync(archivePath, pinnedRelease, cancellationToken).ConfigureAwait(false);
                return (pinnedRelease.ToPublicIdentity(), archivePath);
            }
            catch (RetryableDownloadException exception)
            {
                if (exception.IsForbidden && ++consecutiveForbidden >= 2)
                {
                    throw new CliExitException(1, exception.Message);
                }

                await WaitBeforeRetryAsync(
                    GetPartialLength(archivePath),
                    pinnedRelease?.SizeBytes ?? 0,
                    exception,
                    progress,
                    cancellationToken).ConfigureAwait(false);
            }
        }
    }

    // The name identifies the release, so kept bytes are only ever continued with the same content.
    private static string SelectArchive(string directory, ReleaseIdentity release)
    {
        var archivePath = Path.Combine(directory, Convert.ToHexString(release.Sha256) + ".zip");
        foreach (var otherRelease in Directory.GetFiles(directory).Where(path => path != archivePath))
        {
            File.Delete(otherRelease);
        }

        return archivePath;
    }

    private static async Task DownloadAttemptAsync(
        HttpClient client,
        Uri signedUrl,
        ReleaseIdentity release,
        string archivePath,
        long offset,
        Action responseAccepted,
        Action<AvatarDownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        // The website pins the release identity, while R2 must prove the same object before appending.
        var request = new HttpRequestMessage(HttpMethod.Get, signedUrl);
        if (offset > 0)
        {
            request.Headers.Range = new RangeHeaderValue(offset, null);
            // A download kept from an earlier run has no ETag yet. Its SHA-256 check still covers every byte.
            if (release.ETag is not null) { request.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(release.ETag)); }
        }

        using var response = await SendHeadersAsync(
            client,
            request,
            "The Avatar Engine release server",
            cancellationToken).ConfigureAwait(false);
        try { ValidateReleaseResponse(response, release, offset); }
        catch (CliExitException) when (response.IsSuccessStatusCode)
        {
            // The server sent other bytes than requested, so the next run starts clean instead of asking again.
            File.Delete(archivePath);
            throw;
        }

        responseAccepted();

        Stream source;
        try
        {
            source = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            throw new RetryableDownloadException("The Avatar Engine download could not start.");
        }

        await using (source.ConfigureAwait(false))
        {
            try
            {
                var destination = new FileStream(
                    archivePath,
                    FileMode.OpenOrCreate,
                    FileAccess.Write,
                    FileShare.None,
                    BufferSize,
                    FileOptions.Asynchronous | FileOptions.SequentialScan);
                await using (destination.ConfigureAwait(false))
                {
                    destination.Seek(offset, SeekOrigin.Begin);
                    await CopyAsync(
                        source,
                        destination,
                        offset,
                        release.SizeBytes,
                        progress,
                        cancellationToken).ConfigureAwait(false);
                    await destination.FlushAsync(cancellationToken).ConfigureAwait(false);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new CliExitException(1, "The Avatar Engine ZIP could not be written. Check the destination disk and try again. The download so far is kept.");
            }
        }
    }

    private static async Task CopyAsync(
        Stream source,
        Stream destination,
        long offset,
        long expectedSize,
        Action<AvatarDownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        idle.CancelAfter(IdleTimeout);
        var buffer = new byte[BufferSize];
        var received = offset;
        var lastProgress = Stopwatch.StartNew();

        while (true)
        {
            int count;
            try
            {
                count = await source.ReadAsync(buffer, idle.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && idle.IsCancellationRequested)
            {
                throw new RetryableDownloadException("The Avatar Engine download stopped receiving data for two minutes.");
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException)
            {
                throw new RetryableDownloadException("The Avatar Engine download was interrupted.");
            }

            if (count == 0)
            {
                break;
            }

            if (count > expectedSize - received)
            {
                throw new CliExitException(1, "The Avatar Engine download exceeded its published size. Run the installation again.");
            }

            await destination.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
            received += count;
            idle.CancelAfter(IdleTimeout);
            if (received == expectedSize || lastProgress.Elapsed >= TimeSpan.FromSeconds(1))
            {
                progress?.Invoke(new AvatarDownloadProgress(received, expectedSize));
                lastProgress.Restart();
            }
        }

        if (received != expectedSize)
        {
            throw new RetryableDownloadException("The Avatar Engine download ended before all bytes arrived.");
        }
    }

    private static async Task VerifyAsync(
        string archivePath,
        ReleaseIdentity release,
        CancellationToken cancellationToken)
    {
        byte[] actualHash;
        try
        {
            var file = new FileStream(
                archivePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                BufferSize,
                FileOptions.Asynchronous | FileOptions.SequentialScan);
            await using (file.ConfigureAwait(false))
            {
                actualHash = await SHA256.HashDataAsync(file, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CliExitException(1, "The downloaded Avatar Engine ZIP could not be verified. Check the destination disk and try again.");
        }

        if (!CryptographicOperations.FixedTimeEquals(actualHash, release.Sha256))
        {
            // Damaged bytes cannot be continued.
            File.Delete(archivePath);
            throw new CliExitException(1, "The downloaded Avatar Engine ZIP failed SHA-256 verification. Run the installation again.");
        }
    }

    private async Task WaitBeforeRetryAsync(
        long received,
        long total,
        RetryableDownloadException exception,
        Action<AvatarDownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        var started = timeProvider.GetTimestamp();
        while (timeProvider.GetElapsedTime(started) < RetryDelay)
        {
            var remaining = RetryDelay - timeProvider.GetElapsedTime(started);
            progress?.Invoke(new AvatarDownloadProgress(received, total, remaining, exception.Message));
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Delay(
                remaining < TimeSpan.FromSeconds(1) ? remaining : TimeSpan.FromSeconds(1),
                timeProvider,
                cancellationToken).ConfigureAwait(false);
        }

        progress?.Invoke(new AvatarDownloadProgress(received, total, TimeSpan.Zero, exception.Message));
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Invoke(new AvatarDownloadProgress(received, total, Message: "Reconnecting to the Avatar Engine release."));
    }

    private static async Task<HttpResponseMessage> SendHeadersAsync(
        HttpClient client,
        HttpRequestMessage request,
        string stage,
        CancellationToken cancellationToken)
    {
        using (request)
        using (var headerTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            headerTimeout.CancelAfter(HeaderTimeout);
            try
            {
                return await client.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    headerTimeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new RetryableDownloadException($"{stage} timed out.");
            }
            catch (HttpRequestException)
            {
                throw new RetryableDownloadException($"{stage} could not be reached.");
            }
        }
    }

    /// <summary>Checks the published identity without requesting its signed archive URL.</summary>
    public async Task<AvatarReleaseIdentity> GetReleaseAsync(CancellationToken cancellationToken)
    {
        using var client = httpClientFactory.CreateClient(ClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, ReleaseUrl);
        using var response = await SendHeadersAsync(client, request,
            "The Avatar Engine download service", cancellationToken).ConfigureAwait(false);
        return ReadRelease(response).Release.ToPublicIdentity();
    }

    private (ReleaseIdentity Release, Uri SignedUrl) ReadRelease(HttpResponseMessage response)
    {
        if (IsRetryableStatus(response.StatusCode))
        {
            throw new RetryableDownloadException(
                $"The Avatar Engine download service returned HTTP {(int)response.StatusCode}.");
        }

        if (response.StatusCode != HttpStatusCode.Found)
        {
            throw new CliExitException(1, "The Avatar Engine download service returned an unexpected response. Try again later.");
        }

        var location = ReadSingleHeader(response, "Location");
        var version = ReadSingleHeader(response, "X-Oscova-Avatar-Version");
        var platform = ReadSingleHeader(response, "X-Oscova-Avatar-Platform");
        var sizeText = ReadSingleHeader(response, "X-Oscova-Avatar-Size");
        var sha256Text = ReadSingleHeader(response, "X-Oscova-Avatar-Sha256");

        if (!Uri.TryCreate(location, UriKind.Absolute, out var signedUri) ||
            !string.IsNullOrEmpty(signedUri.UserInfo) || !string.IsNullOrEmpty(signedUri.Fragment) ||
            (_testSource is not null
                ? signedUri.Scheme != _testSource.Scheme || signedUri.Host != _testSource.Host || signedUri.Port != _testSource.Port
                : signedUri.Scheme != Uri.UriSchemeHttps || signedUri.Port != 443 || !IsR2Host(signedUri.Host)))
        {
            throw new CliExitException(1, "The Avatar Engine download service returned an invalid release location.");
        }

        if (!long.TryParse(sizeText, NumberStyles.None, CultureInfo.InvariantCulture, out var sizeBytes) ||
            !new AvatarReleaseIdentity(version, platform, sizeBytes, sha256Text, "published").IsValid())
        {
            throw new CliExitException(1, "The Avatar Engine download service returned invalid release metadata.");
        }

        return (new ReleaseIdentity(
            signedUri.GetLeftPart(UriPartial.Path),
            version,
            platform,
            sizeBytes,
            Convert.FromHexString(sha256Text)), signedUri);
    }

    private static string ReadSingleHeader(HttpResponseMessage response, string name)
    {
        if (!response.Headers.TryGetValues(name, out var values))
        {
            throw new CliExitException(1, "The Avatar Engine download service returned incomplete release metadata.");
        }

        var entries = values.ToArray();
        if (entries is not [{ Length: > 0 } value])
        {
            throw new CliExitException(1, "The Avatar Engine download service returned invalid release metadata.");
        }

        return value;
    }

    private static void ValidateReleaseResponse(
        HttpResponseMessage response,
        ReleaseIdentity release,
        long offset)
    {
        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            throw new RetryableDownloadException(
                "The Avatar Engine release is unavailable or its permission expired.",
                isForbidden: true);
        }

        if (IsRetryableStatus(response.StatusCode))
        {
            throw new RetryableDownloadException(
                $"The Avatar Engine release server returned HTTP {(int)response.StatusCode}.");
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new CliExitException(1, "The published Avatar Engine release was not found. Try again later.");
        }

        var expectedStatus = offset == 0 ? HttpStatusCode.OK : HttpStatusCode.PartialContent;
        if (response.StatusCode != expectedStatus || response.Content.Headers.ContentEncoding.Count > 0)
        {
            var message = offset == 0
                ? "The Avatar Engine release server returned an unexpected response. Try again later."
                : "The Avatar Engine release server did not accept the saved download position. Run the installation again.";
            throw new CliExitException(1, message);
        }

        var etag = response.Headers.ETag;
        if (etag?.IsWeak != false)
        {
            throw new CliExitException(1, "The Avatar Engine release server did not provide a strong object identifier. Try again later.");
        }

        if (release.ETag is null)
        {
            release.ETag = etag.ToString();
        }
        else if (!string.Equals(release.ETag, etag.ToString(), StringComparison.Ordinal))
        {
            throw new CliExitException(1, "The Avatar Engine release changed while downloading. Run the installation again.");
        }

        var remaining = release.SizeBytes - offset;
        if (response.Content.Headers.Contains("Content-Length") &&
            response.Content.Headers.ContentLength != remaining)
        {
            throw new CliExitException(1, "The Avatar Engine release length does not match its published size. Run the installation again.");
        }

        var contentRange = response.Content.Headers.ContentRange;
        if (offset == 0)
        {
            if (response.Content.Headers.Contains("Content-Range"))
            {
                throw new CliExitException(1, "The Avatar Engine release server returned an unexpected byte range. Try again later.");
            }

            return;
        }

        if (contentRange is null ||
            !string.Equals(contentRange.Unit, "bytes", StringComparison.OrdinalIgnoreCase) ||
            contentRange.From != offset ||
            contentRange.To != release.SizeBytes - 1 ||
            contentRange.Length != release.SizeBytes)
        {
            throw new CliExitException(1, "The Avatar Engine release server returned an invalid byte range. Run the installation again.");
        }
    }

    private static bool IsRetryableStatus(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests ||
        (int)statusCode >= 500;

    private static bool IsR2Host(string host)
    {
        // Path-style signing fixes the R2 redirect host shape accepted here.
        if (!host.EndsWith(R2HostSuffix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var accountId = host[..^R2HostSuffix.Length];
        return accountId.Length == 32 && accountId.All(IsAsciiHexCharacter);
    }

    private static bool IsAsciiHexCharacter(char value) =>
        value is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';

    private static long GetPartialLength(string? archivePath)
    {
        try
        {
            return File.Exists(archivePath) ? new FileInfo(archivePath).Length : 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new CliExitException(1, "The incomplete Avatar Engine ZIP could not be inspected. Check the destination disk and try again.");
        }
    }

    private static void CheckFreeSpace(string archivePath, long requiredBytes)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(archivePath));
            if (!string.IsNullOrEmpty(root) && new DriveInfo(root).AvailableFreeSpace < requiredBytes)
            {
                throw new CliExitException(1, "There is not enough disk space to download the Avatar Engine ZIP. Free some space, then install again. A started download is kept.");
            }
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
        {
            // The write path remains authoritative when the platform cannot report capacity.
        }
    }

    private sealed record ReleaseIdentity(
        string ObjectUri,
        string Version,
        string Platform,
        long SizeBytes,
        byte[] Sha256)
    {
        public string? ETag { get; set; }

        public AvatarReleaseIdentity ToPublicIdentity() => new(Version, Platform, SizeBytes, Convert.ToHexString(Sha256), "published");

        public bool Matches(ReleaseIdentity other) =>
            string.Equals(ObjectUri, other.ObjectUri, StringComparison.Ordinal) &&
            string.Equals(Version, other.Version, StringComparison.Ordinal) &&
            string.Equals(Platform, other.Platform, StringComparison.Ordinal) &&
            SizeBytes == other.SizeBytes &&
            CryptographicOperations.FixedTimeEquals(Sha256, other.Sha256);
    }

    private sealed class RetryableDownloadException(string message, bool isForbidden = false) : Exception(message)
    {
        public bool IsForbidden { get; } = isForbidden;
    }
}
