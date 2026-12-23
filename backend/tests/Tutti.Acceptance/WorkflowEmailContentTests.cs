// Traces to: L2-258 AC1–5, L2-257 AC5. Exercise the owner's real dispatcher without contacting a provider.
using System.Net.Http.Json;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Tutti.Acceptance.Support;
using Tutti.Node.Workflows;
using Tutti.Testing;

namespace Tutti.Acceptance;

public sealed partial class WorkflowTests
{
    private static TestNode MailNode()
    {
        var node = new TestNode().WithSetting("Tutti:Web:Port", "8317");
        node.ClientOptions.BaseAddress = new Uri("http://localhost:8317");
        return node.JoinFactory(Factory);
    }

    private static async Task<Guid> SendAlert(TestNode node, string title)
    {
        using var owner = await node.CreateSessionClientAsync();
        (await owner.PutAsJsonAsync(EmailUrl, Account())).EnsureSuccessStatusCode();
        var request = Request(EmailPause(7));
        request["definition"]!["title"] = title;
        var id = (await Start(owner, request))["id"]!.GetValue<Guid>();
        var store = node.Services.GetRequiredService<WorkflowStore>();
        await TestNode.Eventually(() => store.Get(id)!.Pauses![0].Email == "Sent",
            node.Services.GetRequiredService<FakeTimeProvider>());
        Assert.Equal("Paused", store.Get(id)!.Status);
        return id;
    }

    [Fact]
    public async Task Pause_email_names_the_step_in_the_inbox_and_retains_the_local_text_link()
    {
        await using var node = MailNode();
        var id = await SendAlert(node, "Déploiement 東京 🚀");

        var message = Assert.Single(node.Services.GetRequiredService<FakeWorkflowMailer>().Attempts);
        Assert.Contains("Step 7", message.Subject);
        Assert.Contains("attention", message.Subject);
        Assert.DoesNotContain("Déploiement", message.Subject);
        Assert.Contains("Tutti · Workflow paused", message.Body);
        Assert.Contains("Déploiement 東京 🚀", message.Body);
        Assert.Contains("Step 7", message.Body);
        Assert.Contains($"http://localhost:8317/workflows/{id}", message.Body);
        Assert.Contains("computer that started", message.Body);
        Assert.Contains("Continue", message.Body);
        Assert.Contains("Workflows", message.Body);
    }

    [Fact]
    public async Task Pause_email_presents_one_safe_HTML_action_and_keeps_private_instructions_in_Tutti()
    {
        await using var node = MailNode();
        var mail = node.Services.GetRequiredService<FakeWorkflowMailer>();
        string? html = null;
        MailAddress? from = null;
        mail.Send = async (message, ct) =>
        {
            from = message.From;
            var view = message.AlternateViews.SingleOrDefault(v => v.ContentType.MediaType == MediaTypeNames.Text.Html);
            if (view == null) return;
            using var reader = new StreamReader(view.ContentStream, Encoding.UTF8, leaveOpen: true);
            html = await reader.ReadToEndAsync(ct);
        };
        const string name = "Crème & 東京 🚀 <a href=\"https://example.org\">open</a>";
        var id = await SendAlert(node, name + "\r\nBcc: other@example.org");
        var text = Assert.Single(mail.Attempts);
        Assert.Equal("Tutti", from!.DisplayName);
        Assert.Equal("owner@example.org", from.Address);
        Assert.Equal(from.Address, text.Email);
        Assert.DoesNotContain("Crème", text.Subject);
        Assert.Contains(name + " Bcc: other@example.org", text.Body);
        Assert.NotNull(html);
        Assert.Contains("role=\"main\"", html);
        Assert.Contains("Step 7 is waiting in " + System.Net.WebUtility.HtmlEncode(name), html);
        Assert.Contains("Workflow paused", html);
        Assert.Contains("Over to you", html);
        Assert.Contains("step&nbsp;7", html);
        Assert.Contains("Open workflow", html);
        Assert.Contains("computer that started", html);
        Assert.Contains("Continue", html);
        Assert.Contains("Workflows", html);
        Assert.Contains($"href=\"http://localhost:8317/workflows/{id}\"", html);
        Assert.Single(Regex.Matches(html, @"<a\s", RegexOptions.IgnoreCase));
        Assert.Contains(">" + System.Net.WebUtility.HtmlEncode(name), html);
        Assert.DoesNotContain("Fix the staging", html);
        Assert.DoesNotContain(AppPassword, html);
        Assert.DoesNotContain("/continue", html);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<form", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("prefers-color-scheme: dark", html);
        Assert.Contains("max-width: 520px", html);
    }

    [Fact]
    public async Task Pause_email_retry_can_read_both_images_again_after_a_failed_submission()
    {
        await using var node = MailNode();
        using var owner = await node.CreateSessionClientAsync();
        (await owner.PutAsJsonAsync(EmailUrl, Account())).EnsureSuccessStatusCode();
        var store = node.Services.GetRequiredService<WorkflowStore>();
        var time = node.Services.GetRequiredService<FakeTimeProvider>();
        var mail = node.Services.GetRequiredService<FakeWorkflowMailer>();
        var images = new List<(string Id, long Bytes)>();
        mail.Send = async (message, ct) =>
        {
            foreach (var image in message.AlternateViews.Single().LinkedResources)
            {
                var stream = image.ContentStream;
                var start = stream.Position;
                await stream.CopyToAsync(Stream.Null, ct);
                images.Add((image.ContentId, stream.Position - start));
            }
            if (mail.Attempts.Count == 1) throw new IOException("Connection closed.");
        };
        var id = (await Start(owner, Request(EmailPause(2))))["id"]!.GetValue<Guid>();
        await TestNode.Eventually(() => store.Get(id)!.Pauses![0].Email == "Failed", time);
        (await owner.PostAsync(RetryUrl(id, 2), null)).EnsureSuccessStatusCode();
        await TestNode.Eventually(() => store.Get(id)!.Pauses![0].Email == "Sent", time);

        Assert.Equal(2, mail.Attempts.Count);
        Assert.Equal(mail.Attempts.First().Body, mail.Attempts.Last().Body);
        Assert.Equal(4, images.Count);
        Assert.Distinct(images.Select(image => image.Id));
        Assert.All(images, image => Assert.True(image.Bytes > 0));
        Assert.Equal(images.Take(2).Select(image => image.Bytes), images.Skip(2).Select(image => image.Bytes));
        Assert.Equal("Paused", store.Get(id)!.Status);
    }

    [Fact]
    public async Task Pause_email_packages_both_formats_and_the_artwork_in_one_bounded_message()
    {
        await using var node = MailNode();
        var mail = node.Services.GetRequiredService<FakeWorkflowMailer>();
        var directory = Directory.CreateTempSubdirectory("tutti-pickup-");
        try
        {
            // Use the .NET MIME writer in file-only mode. No provider, credentials or socket.
            using var pickup = new SmtpClient
            {
                DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory,
                PickupDirectoryLocation = directory.FullName,
            };
            string? html = null;
            var resources = new Dictionary<string, string>();
            mail.Send = async (message, ct) =>
            {
                await pickup.SendMailAsync(message, ct);
                if (message.AlternateViews.SingleOrDefault() is not { } view) return;
                foreach (var part in view.LinkedResources)
                    resources.Add(part.ContentId, part.ContentType.MediaType);
                view.ContentStream.Position = 0;
                using var reader = new StreamReader(view.ContentStream, Encoding.UTF8, leaveOpen: true);
                html = await reader.ReadToEndAsync(ct);
            };
            await SendAlert(node, new string('"', 200));
            var file = Assert.Single(directory.GetFiles("*.eml"));
            Assert.True(file.Length < 256 * 1024);
            var mime = await File.ReadAllTextAsync(file.FullName);
            Assert.Contains("multipart/alternative", mime);
            Assert.Contains("multipart/related", mime);
            Assert.Contains("text/plain; charset=utf-8", mime, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("text/html; charset=utf-8", mime, StringComparison.OrdinalIgnoreCase);
            Assert.NotNull(html);
            Assert.True(Encoding.UTF8.GetByteCount(html) < 32 * 1024);
            Assert.Contains("alt=\"Tutti\"", html);
            Assert.Contains("alt=\"\"", html);
            Assert.Equal(2, Regex.Matches(html, @"\bsrc\s*=", RegexOptions.IgnoreCase).Count);
            Assert.DoesNotContain("url(", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("@import", html, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(2, resources.Count);
            Assert.Contains("image/png", resources.Values);
            Assert.Contains("image/jpeg", resources.Values);
            foreach (var id in resources.Keys)
            {
                Assert.Contains($"src=\"cid:{id}\"", html);
                Assert.Contains($"Content-ID: <{id}>", mime, StringComparison.OrdinalIgnoreCase);
            }
        }
        finally { directory.Delete(true); }
    }
}
