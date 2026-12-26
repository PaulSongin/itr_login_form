using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace UserManagementApp.Services;

public interface IEmailSender
{
    Task SendConfirmationEmailAsync(EmailJob job, CancellationToken cancellationToken = default);
}

public sealed class WebhookEmailSender(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<WebhookEmailSender> logger) : IEmailSender
{
    public async Task SendConfirmationEmailAsync(EmailJob job, CancellationToken cancellationToken = default)
    {
        var webhookUrl = configuration["Email:WebhookUrl"];
        var webhookSecret = configuration["Email:WebhookSecret"];

        if (string.IsNullOrWhiteSpace(webhookUrl))
        {
            logger.LogInformation(
                "Email webhook is not configured. Confirmation link for {Email}: {Url}",
                job.ToEmail,
                job.ConfirmationUrl);
            return;
        }

        var client = httpClientFactory.CreateClient("EmailWebhook");
        var payload = new WebhookPayload
        {
            Secret = webhookSecret ?? string.Empty,
            To = job.ToEmail,
            Subject = "Confirm your e-mail address",
            HtmlBody = $"""
                <p>Hello, {System.Net.WebUtility.HtmlEncode(job.ToName)}!</p>
                <p>Please confirm your e-mail address by clicking the link below:</p>
                <p><a href="{System.Net.WebUtility.HtmlEncode(job.ConfirmationUrl)}">Confirm e-mail</a></p>
                """
        };

        using var response = await client.PostAsJsonAsync(webhookUrl, payload, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogError(
                "Email webhook returned {StatusCode} for {Email}: {Body}",
                response.StatusCode,
                job.ToEmail,
                body);
        }
        else
        {
            logger.LogInformation("Confirmation email sent via webhook to {Email}.", job.ToEmail);
        }
    }

    private sealed class WebhookPayload
    {
        [JsonPropertyName("secret")]
        public string Secret { get; init; } = string.Empty;

        [JsonPropertyName("to")]
        public string To { get; init; } = string.Empty;

        [JsonPropertyName("subject")]
        public string Subject { get; init; } = string.Empty;

        [JsonPropertyName("htmlBody")]
        public string HtmlBody { get; init; } = string.Empty;
    }
}
