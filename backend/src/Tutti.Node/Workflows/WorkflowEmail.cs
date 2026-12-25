using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;

namespace Tutti.Node.Workflows;

/// <summary>Composes emails about runs without access to credentials, prompts or job output (L2-258, L2-281).</summary>
internal static class WorkflowEmail
{
    /// <summary>The parts of an email that differ. <see cref="Copy"/> and <see cref="Note"/> are HTML and already encoded.</summary>
    private sealed record Content(string Status, string Preview, string Heading, string Copy, string Note, bool Art);

    private const string Strong = "<strong style=\"color:#16151a;font-weight:600;\">";

    public static MailMessage Compose(string address, WorkflowNotification item, int port)
    {
        var title = Line(item.Title);
        var step = item.CardId;
        var url = Url(item.RunId, port);
        var encoded = WebUtility.HtmlEncode(title);
        // The link only opens the run; a decision is made there (L2-286 AC6).
        var (then, choice) = item.Decides ? ("then decide there.", "then decide&nbsp;there.")
            : ("then choose Continue.", $"then choose&nbsp;{Strong}Continue</strong>.");
        return Message(address, $"Workflow paused · Step {step} needs your attention", $"""
            Tutti · Workflow paused

            {title}
            Step {step} is paused and needs your attention.

            Follow the instructions in Tutti, {then}
            Open the workflow on the computer that started this run.

            {url}

            If the link doesn’t open, find the paused run in Workflows.
            """, url, new("Workflow paused", $"Step {step} is waiting in {encoded}. Open the run on the computer that started it.", "Over to you",
            $"<strong dir=\"auto\" style=\"color:#16151a;font-weight:600;\">{encoded}</strong> is waiting at {Strong}step&nbsp;{step}</strong>. Follow the instructions in Tutti, {choice}",
            $"Use the computer that started this run. If the link doesn’t open, find the paused run in {Strong}Workflows</strong>.", Art: true));
    }

    /// <summary>What happened in a run (L2-281). Names steps and causes in Tutti's own words, never what an agent or a prompt said.</summary>
    public static MailMessage Compose(string address, RunEmail about, int port)
    {
        var title = Line(about.Title);
        var url = Url(about.RunId, port);
        var over = about.Events.Any(e => e.Kind == "finished");
        var help = about.Events.Where(e => e.Kind != "finished").ToArray();
        var status = !over ? "Needs you" : about.Failed > 0 ? "Workflow failed" : "Workflow finished";
        var subject = !over ? $"Workflow needs you · {Line(help[0].Step!)}{(help.Length > 1 ? $" and {help.Length - 1} more" : "")}"
            : $"{status} · {Count(about.Succeeded, "job")} succeeded";
        var counts = $"{about.Succeeded} succeeded, {about.Failed} failed, {about.Skipped} skipped. Elapsed: {Span(about.Elapsed)}.";
        // A long list helps nobody in an inbox. The page has all of it.
        const int most = 10;
        var more = help.Length > most ? $"And {help.Length - most} more." : "";
        var lines = help.Take(most).Select(e => (Step: Line(e.Step!), Cause: Line(e.Cause!), Action: Line(e.Action!))).ToArray();
        var text = $"Tutti · {status}\n\n{title}\n{counts}\n\n"
            + string.Concat(lines.Select(l => $"{l.Step}\n{l.Cause}\n{l.Action}\n\n")) + (more.Length > 0 ? more + "\n\n" : "")
            + $"Open the workflow on the computer that started this run.\n\n{url}\n\nIf the link doesn’t open, find the run in Workflows.";
        static string E(string value) => WebUtility.HtmlEncode(value);
        var html = $"<strong dir=\"auto\" style=\"color:#16151a;font-weight:600;\">{E(title)}</strong><br>{counts}"
            + string.Concat(lines.Select(l => $"<br><br><strong dir=\"auto\" style=\"color:#16151a;font-weight:600;\">{E(l.Step)}</strong><br>{E(l.Cause)}<br>{E(l.Action)}"))
            + (more.Length > 0 ? "<br><br>" + more : "");
        return Message(address, subject, text, url, new(status, $"{E(title)}: {counts}", !over ? "Over to you" : about.Failed > 0 ? "It stopped" : "All done", html,
            $"Use the computer that started this run. If the link doesn’t open, find the run in {Strong}Workflows</strong>.", Art: false));
    }

    private static string Url(Guid run, int port) => $"http://localhost:{port}/workflows/{run}";

    private static string Line(string text) => string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));

    private static string Count(int n, string noun) => $"{n} {noun}{(n == 1 ? "" : "s")}";

    private static string Span(TimeSpan span) => span.TotalHours >= 1 ? $"{(int)span.TotalHours} h {span.Minutes:00} min"
        : span.TotalMinutes >= 1 ? $"{span.Minutes} min" : $"{span.Seconds} s";

    private static MailMessage Message(string address, string subject, string text, string url, Content content)
    {
        var message = new MailMessage
        {
            From = new MailAddress(address, "Tutti"),
            To = { new MailAddress(address) },
            SubjectEncoding = Encoding.UTF8,
            Subject = subject,
            BodyEncoding = Encoding.UTF8,
            Body = text,
        };
        try
        {
            var logo = $"logo-{Guid.NewGuid():N}@tutti.local";
            var art = $"pause-{Guid.NewGuid():N}@tutti.local";
            var view = AlternateView.CreateAlternateViewFromString(Html(content, url, logo, art), Encoding.UTF8, MediaTypeNames.Text.Html);
            message.AlternateViews.Add(view);
            view.LinkedResources.Add(Image("tutti.png", MediaTypeNames.Image.Png, logo));
            if (content.Art) view.LinkedResources.Add(Image("workflow-pause.jpg", MediaTypeNames.Image.Jpeg, art));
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

    // Essential styling stays inline for clients that discard the head. Titles are encoded before they get here.
    private static string Html(Content content, string url, string logo, string art) => $$"""
        <!doctype html>
        <html lang="en">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <meta name="color-scheme" content="light dark">
          <meta name="supported-color-schemes" content="light dark">
          <meta name="x-apple-disable-message-reformatting">
          <title>{{content.Status}}</title>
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
          <div hidden aria-hidden="true" style="display:none;max-height:0;overflow:hidden;mso-hide:all;">{{content.Preview}}</div>
          <div role="main" aria-label="Tutti" lang="en">
          <table role="presentation" class="tutti-email__canvas" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="#f6f3ee" style="table-layout:fixed;">
          <tr><td align="center" class="tutti-email__inbox" style="padding:48px 16px;">
            <!--[if mso]><table role="presentation" width="600" cellpadding="0" cellspacing="0" border="0"><tr><td><![endif]-->
            <table role="presentation" class="tutti-email__sheet" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="#fbfaf7" style="max-width:600px;table-layout:fixed;border:1px solid #e2ddd4;border-radius:16px;overflow:hidden;">
              <tr><td class="tutti-email__header" bgcolor="#0e0d12" style="padding:32px 40px 4px;border-radius:15px 15px 0 0;">
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                  <tr><td><img class="tutti-email__logo" src="cid:{{logo}}" alt="Tutti" width="108" style="display:block;width:108px;height:auto;color:#f6f3ee;font:bold 18px Arial,sans-serif;"></td>
                  <td align="right" class="tutti-email__status" style="padding-left:8px;color:#f6f3ee;font-family:'JetBrains Mono',Menlo,Consolas,monospace;font-size:12px;font-weight:600;line-height:18px;letter-spacing:1.2px;text-transform:uppercase;">{{content.Status}}</td></tr>
                </table>
              </td></tr>
              <tr><td bgcolor="#0e0d12" style="height:20px;font-size:0;line-height:0;">{{(content.Art ? $"<img src=\"cid:{art}\" alt=\"\" width=\"598\" style=\"display:block;width:100%;height:auto;border:0;\">" : "")}}</td></tr>
              <tr><td align="left" class="tutti-email__body" style="padding:32px 40px;font-family:Inter,-apple-system,BlinkMacSystemFont,'Segoe UI',Arial,sans-serif;">
                <h1 class="tutti-email__heading" style="margin:0 0 16px;font-size:48px;line-height:52px;font-weight:700;letter-spacing:-0.04em;color:#16151a;">{{content.Heading}}<span style="color:#e8432a;">.</span></h1>
                <p class="tutti-email__copy" style="margin:0;color:#625d56;font-size:18px;line-height:28px;overflow-wrap:anywhere;word-wrap:break-word;word-break:break-word;">
                  {{content.Copy}}
                </p>
                <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"><tr><td align="left" style="padding:24px 0;">
                  <table role="presentation" class="tutti-email__button" cellpadding="0" cellspacing="0" border="0">
                    <tr><td align="center" bgcolor="#c9381f" style="border-radius:8px;mso-padding-alt:14px 24px;">
                      <a class="tutti-email__action" href="{{url}}" style="display:block;border-radius:8px;text-decoration:none;padding:14px 24px;color:#ffffff;background-color:#c9381f;font-family:Inter,-apple-system,BlinkMacSystemFont,'Segoe UI',Arial,sans-serif;font-size:16px;font-weight:600;line-height:24px;">Open workflow &nbsp;<span aria-hidden="true" style="font-size:20px;line-height:0;">→</span></a>
                    </td></tr>
                  </table>
                </td></tr></table>
                <p class="tutti-email__note" style="margin:0;padding-top:20px;border-top:1px solid #e2ddd4;color:#625d56;font-size:14px;line-height:21px;">{{content.Note}}</p>
              </td></tr>
            </table>
            <!--[if mso]></td></tr></table><![endif]-->
          </td></tr></table>
          </div>
        </body>
        </html>
        """;
}
