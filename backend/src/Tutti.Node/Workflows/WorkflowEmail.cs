using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;

namespace Tutti.Node.Workflows;

/// <summary>Compose a pause alert without access to credentials, prompts or job output (L2-258).</summary>
internal static class WorkflowEmail
{
    public static MailMessage Compose(string address, WorkflowNotification item, int port)
    {
        var title = string.Join(' ', item.Title.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
        var step = item.CardId;
        var url = $"http://localhost:{port}/workflows/{item.RunId}";
        var message = new MailMessage
        {
            From = new MailAddress(address, "Tutti"),
            To = { new MailAddress(address) },
            SubjectEncoding = Encoding.UTF8,
            Subject = $"Workflow paused · Step {step} needs your attention",
            BodyEncoding = Encoding.UTF8,
            Body = $"""
                Tutti · Workflow paused

                {title}
                Step {step} is paused and needs your attention.

                Follow the instructions in Tutti, then choose Continue.
                Open the workflow on the computer that started this run.

                {url}

                If the link doesn’t open, find the paused run in Workflows.
                """,
        };
        try
        {
            var logo = $"logo-{Guid.NewGuid():N}@tutti.local";
            var art = $"pause-{Guid.NewGuid():N}@tutti.local";
            var html = Html(WebUtility.HtmlEncode(title), step, url, logo, art);
            var view = AlternateView.CreateAlternateViewFromString(html, Encoding.UTF8, MediaTypeNames.Text.Html);
            message.AlternateViews.Add(view);
            view.LinkedResources.Add(Image("tutti.png", MediaTypeNames.Image.Png, logo));
            view.LinkedResources.Add(Image("workflow-pause.jpg", MediaTypeNames.Image.Jpeg, art));
            return message;
        }
        catch
        {
            message.Dispose();
            throw;
        }
    }

    private static LinkedResource Image(string name, string mediaType, string id)
    {
        var stream = typeof(WorkflowEmail).Assembly.GetManifestResourceStream("Tutti.Email." + name)
            ?? throw new InvalidOperationException("Missing embedded email artwork.");
        return new LinkedResource(stream, mediaType) { ContentId = id, TransferEncoding = TransferEncoding.Base64 };
    }

    // Essential styling stays inline for clients that discard the head. Only the title is user-supplied.
    private static string Html(string encodedTitle, int step, string url, string logo, string art) => $$"""
        <!doctype html>
        <html lang="en">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <meta name="color-scheme" content="light dark">
          <meta name="supported-color-schemes" content="light dark">
          <meta name="x-apple-disable-message-reformatting">
          <title>Workflow paused</title>
          <style>
            :root { color-scheme: light dark; }
            .tutti-email__sheet table { mso-table-lspace:0; mso-table-rspace:0; }
            .tutti-email__action:hover { background-color:#b3301a !important; }
            .tutti-email__action:focus { outline:3px solid #16151a; outline-offset:4px; }
            @media (max-width: 520px) {
              .tutti-email__inbox { padding:16px 8px !important; }
              .tutti-email__header { padding:24px 24px 8px !important; }
              .tutti-email__logo { width:88px !important; }
              .tutti-email__status { font-size:11px !important; letter-spacing:1px !important; }
              .tutti-email__body { padding:24px !important; }
              .tutti-email__heading { font-size:36px !important; line-height:40px !important; }
              .tutti-email__copy { font-size:16px !important; line-height:24px !important; }
              .tutti-email__button { width:100% !important; }
            }
            @media (prefers-color-scheme: dark) {
              .tutti-email__canvas { background-color:#0e0d12 !important; }
              .tutti-email__sheet { background-color:#15141a !important; }
              .tutti-email__sheet, .tutti-email__note { border-color:#29272f !important; }
              .tutti-email__copy, .tutti-email__note { color:#aaa49b !important; }
              .tutti-email__heading, .tutti-email__body strong { color:#f6f3ee !important; }
              .tutti-email__action:focus { outline-color:#f6f3ee; }
            }
          </style>
        </head>
        <body class="tutti-email__canvas" style="margin:0;padding:0;background-color:#f6f3ee;">
          <div hidden aria-hidden="true" style="display:none;max-height:0;overflow:hidden;mso-hide:all;">Step {{step}} is waiting in {{encodedTitle}}. Open the run on the computer that started it.</div>
          <div role="main" aria-label="Tutti" lang="en">
          <table role="presentation" class="tutti-email__canvas" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="#f6f3ee" style="table-layout:fixed;">
          <tr><td align="center" class="tutti-email__inbox" style="padding:48px 16px;">
            <!--[if mso]><table role="presentation" width="600" cellpadding="0" cellspacing="0" border="0"><tr><td><![endif]-->
            <table role="presentation" class="tutti-email__sheet" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="#fbfaf7" style="max-width:600px;table-layout:fixed;border:1px solid #e2ddd4;border-radius:16px;overflow:hidden;">
              <tr><td class="tutti-email__header" bgcolor="#0e0d12" style="padding:32px 40px 4px;border-radius:15px 15px 0 0;">
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                  <tr><td><img class="tutti-email__logo" src="cid:{{logo}}" alt="Tutti" width="108" style="display:block;width:108px;height:auto;color:#f6f3ee;font:bold 18px Arial,sans-serif;"></td>
                  <td align="right" class="tutti-email__status" style="padding-left:8px;color:#f6f3ee;font-family:'JetBrains Mono',Menlo,Consolas,monospace;font-size:12px;font-weight:600;line-height:18px;letter-spacing:1.2px;text-transform:uppercase;">Workflow paused</td></tr>
                </table>
              </td></tr>
              <tr><td bgcolor="#0e0d12" style="height:20px;font-size:0;line-height:0;"><img src="cid:{{art}}" alt="" width="598" style="display:block;width:100%;height:auto;border:0;"></td></tr>
              <tr><td align="left" class="tutti-email__body" style="padding:32px 40px;font-family:Inter,-apple-system,BlinkMacSystemFont,'Segoe UI',Arial,sans-serif;">
                <h1 class="tutti-email__heading" style="margin:0 0 16px;font-size:48px;line-height:52px;font-weight:700;letter-spacing:-0.04em;color:#16151a;">Over to you<span style="color:#e8432a;">.</span></h1>
                <p class="tutti-email__copy" style="margin:0;color:#625d56;font-size:18px;line-height:28px;overflow-wrap:anywhere;word-wrap:break-word;word-break:break-word;">
                  <strong dir="auto" style="color:#16151a;font-weight:600;">{{encodedTitle}}</strong> is waiting at <strong style="color:#16151a;font-weight:600;">step&nbsp;{{step}}</strong>. Follow the instructions in Tutti, then choose&nbsp;<strong style="color:#16151a;font-weight:600;">Continue</strong>.
                </p>
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"><tr><td align="left" style="padding:24px 0;">
                  <table role="presentation" class="tutti-email__button" cellpadding="0" cellspacing="0" border="0">
                    <tr><td align="center" bgcolor="#c9381f" style="border-radius:8px;mso-padding-alt:14px 24px;">
                      <a class="tutti-email__action" href="{{url}}" style="display:block;border-radius:8px;text-decoration:none;padding:14px 24px;color:#ffffff;background-color:#c9381f;font-family:Inter,-apple-system,BlinkMacSystemFont,'Segoe UI',Arial,sans-serif;font-size:16px;font-weight:600;line-height:24px;">Open workflow &nbsp;<span aria-hidden="true" style="font-size:20px;line-height:0;">→</span></a>
                    </td></tr>
                  </table>
                </td></tr></table>
                <p class="tutti-email__note" style="margin:0;padding-top:20px;border-top:1px solid #e2ddd4;color:#625d56;font-size:14px;line-height:21px;">Use the computer that started this run. If the link doesn’t open, find the paused run in <strong style="color:#16151a;font-weight:600;">Workflows</strong>.</p>
              </td></tr>
            </table>
            <!--[if mso]></td></tr></table><![endif]-->
          </td></tr></table>
          </div>
        </body>
        </html>
        """;
}
