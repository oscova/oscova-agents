using System.IO.Compression;
using System.Security.Cryptography;

namespace Oscova.Agents.Plugins.LiveVoice;

/// <summary>The versioned local wake model selected independently of the final speech recognizer.</summary>
internal sealed record LiveVoiceModel(string Culture, string Id, long Bytes, string Sha256)
{
    internal static IReadOnlyList<LiveVoiceModel> Catalog { get; } =
    [
        new("en-US", "vosk-model-small-en-us-0.15", 41205931, "30f26242c4eb449f948e42cb302dd7a686cb29a3423a8367f99ff41780942498"),
        new("es-ES", "vosk-model-small-es-0.42", 39817833, "09b239888f633ef2f0b4e09736e3d9936acfd810bc65d53fad45261762c6511f"),
        new("zh-CN", "vosk-model-small-cn-0.22", 43898754, "3af8b0e7e0f835ae9d414ce5df580237a3cfb08d586c9fbbb0f7ff29ad5b14ba"),
        new("hi-IN", "vosk-model-small-hi-0.22", 44458845, "7c50a10866889f0ac21d912c20537a055a597ed09fc1d3e5bcd798f9f0017e48"),
        new("fr-FR", "vosk-model-small-fr-0.22", 42233323, "cabf6180e177eb9b3a9a9d43a437bd5e549f3a7d09525e5d69a3fed787be12ad"),
        new("pt-BR", "vosk-model-small-pt-0.3", 32453112, "6e1ce909032e1afa7a88e68a3d628ecafff302bdf195befab308826c395e93b7"),
        new("ar-SA", "vosk-model-small-ar-0.3", 104351896, "8696c91f39ec67a08c513845cfac26dbd4e81937be4fba25233e6c5435c18ca9")
    ];

    internal string DirectoryPath(AgentPluginContext context) => Path.Combine(context.ModelStorageDirectory, "vosk", Id);

    // Downloads are shared by users. Only publish a directory after the entire archive verifies and Vosk opens it.
    private static readonly SemaphoreSlim InstallLock = new(1, 1);

    internal async Task InstallAsync(AgentPluginContext context, CancellationToken ct)
    {
        string destination = DirectoryPath(context);
        await InstallLock.WaitAsync(ct).ConfigureAwait(false);

        try
        {
            if (Directory.Exists(destination)) { return; }

            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            string zip = destination + ".zip";
            string staging = destination + ".extracting";
            try
            {
                // Hash and extract only after the shared transfer has published the complete archive.
                await context.EnsureDownloadAsync(Id, $"https://alphacephei.com/vosk/models/{Id}.zip", zip, waitForFile: true, ct).ConfigureAwait(false);
                await using (var file = File.OpenRead(zip))
                {
                    var digest = await SHA256.HashDataAsync(file, ct).ConfigureAwait(false);
                    if (!StringComparer.OrdinalIgnoreCase.Equals(Convert.ToHexString(digest), Sha256))
                    {
                        throw new InvalidDataException($"The downloaded model '{Id}' failed its SHA-256 check.");
                    }
                }

                if (Directory.Exists(staging)) { Directory.Delete(staging, recursive: true); }

                await ZipFile.ExtractToDirectoryAsync(zip, staging, ct).ConfigureAwait(false);
                var extracted = Path.Combine(staging, Id);
                VoskLibrary.Load(context.PluginDirectory);
                using (VoskLibrary.OpenModel(extracted)) { }

                Directory.Move(extracted, destination);
            }
            finally
            {
                File.Delete(zip);
                if (Directory.Exists(staging)) { Directory.Delete(staging, recursive: true); }
            }
        }
        finally { InstallLock.Release(); }
    }
}
