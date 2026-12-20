using System.Net;
using System.Net.Http.Headers;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tutti.Cli;

/// <summary>
/// Calls Tutti's client API with the token from <c>TUTTI_TOKEN</c>, and turns every failure into the exit code and
/// message of L2-079: a refused token 3, a refused request 4 with Tutti's own words, and Tutti out of reach 5. A call
/// that loses its answer (the connection ends, or the gateway can't reach the node) is sent again, at most twice, with
/// the same body and headers, so a job sent with an <c>Idempotency-Key</c> is created once.
/// </summary>
public sealed class TuttiApi : IDisposable
{
    public const int Attempts = 3;

    private readonly HttpClient _http;
    private readonly Uri _base;
    private readonly TimeSpan _retryDelay;

    public TuttiApi(Uri address, string token, CliContext context, System.Security.Cryptography.X509Certificates.X509Certificate2? authority = null)
    {
        _base = address;
        _retryDelay = context.RetryDelay ?? TimeSpan.FromSeconds(1);
        _http = context.Handler is not null ? new HttpClient(context.Handler, disposeHandler: false)
            : authority is null ? new HttpClient()
            : new HttpClient(new SocketsHttpHandler { SslOptions = { RemoteCertificateValidationCallback = Authorities.Trusting(authority) } });
        _http.Timeout = TimeSpan.FromSeconds(30);
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("tutti", TuttiCli.Version));
    }

    public void Dispose() => _http.Dispose();

    public async Task<(JsonNode Body, HttpResponseMessage Response)> SendAsync(HttpMethod method, string path, JsonNode? body = null,
        IReadOnlyDictionary<string, string>? headers = null, CancellationToken cancel = default)
    {
        var text = body?.ToJsonString();
        for (var attempt = 1; ; attempt++)
        {
            using var request = new HttpRequestMessage(method, new Uri(_base, path));
            if (text is not null) request.Content = new StringContent(text, Encoding.UTF8, "application/json");
            foreach (var (name, value) in headers ?? new Dictionary<string, string>()) request.Headers.TryAddWithoutValidation(name, value);
            HttpResponseMessage response;
            try
            {
                response = await _http.SendAsync(request, cancel);
            }
            catch (HttpRequestException e) when (Untrusted(e))
            {
                throw UntrustedFailure();
            }
            catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException && !cancel.IsCancellationRequested)
            {
                if (attempt < Attempts)
                {
                    await Task.Delay(_retryDelay * attempt, cancel);
                    continue;
                }
                throw new CliFailure(ExitCodes.Unreachable, $"Can't reach Tutti at {Show(_base)}: {Reason(e)}");
            }

            if (response.StatusCode is HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout && attempt < Attempts)
            {
                response.Dispose();
                await Task.Delay(_retryDelay * attempt, cancel);
                continue;
            }
            var answer = await response.Content.ReadAsStringAsync(cancel);
            JsonNode? parsed = null;
            try { parsed = answer.Length == 0 ? null : JsonNode.Parse(answer); }
            catch (JsonException) { }
            if (response.IsSuccessStatusCode) return (parsed ?? new JsonObject(), response);
            throw Refusal(response.StatusCode, parsed as JsonObject, answer);
        }
    }

    /// <summary>
    /// Opens a Server-Sent Events stream (L2-083): the answer once its headers arrive, its body still to read. It is not
    /// tried again here; the caller connects again after a drop.
    /// </summary>
    public async Task<HttpResponseMessage> StreamAsync(string path, CancellationToken cancel)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_base, path));
        request.Headers.Accept.ParseAdd("text/event-stream");
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel);
        }
        catch (HttpRequestException e) when (Untrusted(e))
        {
            throw UntrustedFailure();
        }
        catch (Exception e) when (e is HttpRequestException or IOException or TaskCanceledException && !cancel.IsCancellationRequested)
        {
            throw new CliFailure(ExitCodes.Unreachable, $"Can't reach Tutti at {Show(_base)}: {Reason(e)}");
        }
        if (response.IsSuccessStatusCode) return response;
        using (response)
        {
            var answer = await response.Content.ReadAsStringAsync(cancel);
            JsonNode? parsed = null;
            try { parsed = answer.Length == 0 ? null : JsonNode.Parse(answer); }
            catch (JsonException) { }
            throw Refusal(response.StatusCode, parsed as JsonObject, answer);
        }
    }

    private CliFailure UntrustedFailure() => new(ExitCodes.Unreachable,
        $"The certificate of {_base.Host} is not trusted. Pass --cacert <file> with Tutti's certificate authority, which you can download in Tutti, under Clients & network, then Network.");

    private CliFailure Refusal(HttpStatusCode status, JsonObject? problem, string text)
    {
        var title = problem?["title"]?.GetValue<string>();
        var detail = problem?["detail"]?.GetValue<string>();
        if (status is HttpStatusCode.Unauthorized or HttpStatusCode.TooManyRequests)
            return new CliFailure(ExitCodes.Token, $"Tutti refused the token: {detail ?? title ?? status.ToString()}", status);
        if ((int)status >= 500)
            return new CliFailure(ExitCodes.Unreachable, $"Tutti at {Show(_base)} answered {(int)status} {title ?? status.ToString()}.");
        var lines = new StringBuilder($"Tutti refused the request: {title ?? (text.Length > 0 ? text : status.ToString())}");
        if (detail is not null) lines.Append($"\n{detail}");
        if (problem?["errors"] is JsonObject errors)
            foreach (var (field, messages) in errors)
                foreach (var message in messages as JsonArray ?? [])
                    lines.Append($"\n  {(field.Length == 0 ? "body" : field)}: {message}");
        return new CliFailure(ExitCodes.Refused, lines.ToString(), status);
    }

    private static bool Untrusted(HttpRequestException e) =>
        e.InnerException is AuthenticationException || e.HttpRequestError == HttpRequestError.SecureConnectionError;

    private static string Show(Uri address) => address.GetLeftPart(UriPartial.Authority);

    private static string Reason(Exception e) => e switch
    {
        TaskCanceledException => "it did not answer within 30 s.",
        HttpRequestException { HttpRequestError: HttpRequestError.ConnectionError } => "nothing answers there. Is Tutti running?",
        HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError } => "the name was not found on this network.",
        _ => "the connection ended before Tutti answered.",
    };
}
