using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace AntigravityUsageTracker.Services;

public static class WebhookService
{
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(5)
    };

    public static async Task SendAsync(string url, string message)
    {
        if (string.IsNullOrWhiteSpace(url)
            || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return;
        try
        {
            using var content = new StringContent(JsonSerializer.Serialize(new { content = message }),
                Encoding.UTF8, "application/json");
            using var resp = await Client.PostAsync(uri, content).ConfigureAwait(false);
            if (!resp.IsSuccessStatusCode)
                ErrorLog.Write("WebhookService.SendAsync", new HttpRequestException("HTTP " + (int)resp.StatusCode));
        }
        catch (Exception ex)
        {
            // Log only the exception type/message with the secret URL redacted.
            string safeMsg = RedactUri(ex.Message, uri);
            ErrorLog.Write("WebhookService.SendAsync", new InvalidOperationException($"{ex.GetType().Name}: {safeMsg}"));
        }
    }

    private static string RedactUri(string message, Uri uri)
    {
        if (string.IsNullOrEmpty(message)) return "";
        string redacted = message.Replace(uri.AbsoluteUri, "[redacted-url]", StringComparison.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(uri.PathAndQuery) && uri.PathAndQuery != "/")
            redacted = redacted.Replace(uri.PathAndQuery, "/[redacted]", StringComparison.OrdinalIgnoreCase);
        return redacted;
    }
}
