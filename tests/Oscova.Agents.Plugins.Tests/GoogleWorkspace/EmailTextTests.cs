using Oscova.Agents.Plugins.GoogleWorkspace;

namespace Oscova.Agents.Plugins.Tests.GoogleWorkspace;

/// <summary>Checks sender authentication on recorded provider headers and reply text extraction.</summary>
public sealed class EmailTextTests
{
    // Recorded shapes: Gmail receiving from Outlook.com, and Exchange Online receiving from Gmail.
    private const string GmailPass = "mx.google.com;\r\n       dkim=pass header.i=@outlook.com header.s=selector1 header.b=Ab12;\r\n       arc=pass (i=1);\r\n       spf=pass (google.com: domain of owner@outlook.com designates 40.92.1.1 as permitted sender) smtp.mailfrom=owner@outlook.com;\r\n       dmarc=pass (p=NONE sp=QUARANTINE dis=NONE) header.from=outlook.com";
    private const string OutlookPass = "spf=pass (sender IP is 209.85.1.1) smtp.mailfrom=gmail.com; dkim=pass (signature was verified) header.d=gmail.com;dmarc=pass action=none header.from=gmail.com;compauth=pass reason=100";

    [Theory]
    [InlineData(GmailPass, "owner@outlook.com", true)]
    [InlineData(OutlookPass, "owner@gmail.com", true)]
    [InlineData("spf=pass smtp.mailfrom=gmail.com; dkim=pass header.d=gmail.com; dmarc=none header.from=gmail.com", "owner@gmail.com", true)]
    [InlineData("mx.google.com; dkim=pass header.i=@evil.test header.d=evil.test; spf=softfail; dmarc=fail (p=NONE) header.from=outlook.com", "owner@outlook.com", false)]
    [InlineData("spf=fail smtp.mailfrom=gmail.com; dkim=none (message not signed) header.d=none;dmarc=fail action=none header.from=gmail.com", "owner@gmail.com", false)]
    [InlineData(null, "owner@gmail.com", false)]
    public void IsAuthenticated_TrustsOnlyAPassForTheFromDomain(string? header, string from, bool expected)
        => Assert.Equal(expected, EmailText.IsAuthenticated(header, from));

    [Theory]
    [InlineData("yes\r\n\r\nOn Mon, 7 Dec 2026 at 10:00, Oscova <oscova@example.test> wrote:\r\n> Approve the tool? Reply yes or no.", "yes")]
    [InlineData("no thanks\n\nOn Mon, 7 Dec 2026 at 10:00, Oscova <oscova@example.test>\nwrote:\n> yes", "no thanks")]
    [InlineData("Approve it\n\nSent from my iPhone", "Approve it")]
    [InlineData("deny\n\nGet Outlook for Android\n________________________________\nFrom: Oscova\nSent: Monday\nyes", "deny")]
    [InlineData("Summarize my day\n-- \nOwner", "Summarize my day")]
    public void ExtractReply_KeepsOnlyTheSendersOwnWords(string text, string expected)
        => Assert.Equal(expected, EmailText.ExtractReply(text));
}
