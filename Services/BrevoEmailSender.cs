using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace UserManagementApp.Services;

public interface IEmailSender
{
    Task SendConfirmationEmailAsync(EmailJob job, CancellationToken cancellationToken = default);
}

public sealed class BrevoEmailSender(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<BrevoEmailSender> logger) : IEmailSender
{
    private const string BrevoEndpoint = "https://api.brevo.com/v3/smtp/email";

    public async Task SendConfirmationEmailAsync(EmailJob job, CancellationToken cancellationToken = default)
    {
        var apiKey = configuration["Brevo:ApiKey"];
        var senderEmail = configuration["Brevo:SenderEmail"];
        var senderName = configuration["Brevo:SenderName"] ?? "The App";

        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(senderEmail))
        {
            logger.LogInformation(
                "Brevo is not configured. Confirmation link for {Email}: {Url}",
                job.ToEmail,
                job.ConfirmationUrl);
            return;
        }

        var client = httpClientFactory.CreateClient("Brevo");
        using var request = new HttpRequestMessage(HttpMethod.Post, BrevoEndpoint);
        request.Headers.Add("api-key", apiKey);
        request.Content = JsonContent.Create(new BrevoEmailPayload
        {
            Sender = new BrevoContact { Name = senderName, Email = senderEmail },
            To = [new BrevoContact { Name = job.ToName, Email = job.ToEmail }],
            Subject = "Confirm your e-mail address",
            HtmlContent = $"""
                <p>Hello, {System.Net.WebUtility.HtmlEncode(job.ToName)}!</p>
                <p>Please confirm your e-mail address by clicking the link below:</p>
                <p><a href="{System.Net.WebUtility.HtmlEncode(job.ConfirmationUrl)}">Confirm e-mail</a></p>
                """
        });

        using var response = await client.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            logger.LogError(
                "Brevo returned {StatusCode} while sending confirmation email to {Email}: {Body}",
                response.StatusCode,
                job.ToEmail,
                body);
        }
    }

    private sealed class BrevoEmailPayload
    {
        [JsonPropertyName("sender")]
        public BrevoContact Sender { get; init; } = new();

        [JsonPropertyName("to")]
        public List<BrevoContact> To { get; init; } = [];

        [JsonPropertyName("subject")]
        public string Subject { get; init; } = string.Empty;

        [JsonPropertyName("htmlContent")]
        public string HtmlContent { get; init; } = string.Empty;
    }

    private sealed class BrevoContact
    {
        [JsonPropertyName("name")]
        public string Name { get; init; } = string.Empty;

        [JsonPropertyName("email")]
        public string Email { get; init; } = string.Empty;
    }
}
