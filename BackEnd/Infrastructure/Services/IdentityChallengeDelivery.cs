using System.Net;
using System.Net.Mail;
using System.Text.Json;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Common.Settings;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Infrastructure.Services;

// Dedicated secret-bearing channel: no notification history, no provider-response or URL logging.
// Use only TLS SMTP and the configured official Kavenegar HTTPS endpoint.
public sealed class IdentityChallengeDelivery(IOptions<SmtpOptions> smtpOptions,IOptions<SmsOptions> smsOptions) : IIdentityChallengeDelivery
{
    private static readonly HttpClient Http=new(new SocketsHttpHandler { AllowAutoRedirect=false, ActivityHeadersPropagator=null });
    public bool CanSend(string kind,string destination)
    {
        var smtp=smtpOptions.Value; var sms=smsOptions.Value;
        return kind=="email" ? smtp.Enabled && smtp.UseSsl && !string.IsNullOrWhiteSpace(smtp.Host)
            && !string.IsNullOrWhiteSpace(smtp.FromAddress)
            : kind=="phone" && destination.StartsWith("+98",StringComparison.Ordinal)
              && sms.Enabled && string.Equals(sms.Provider,"Kavenegar",StringComparison.OrdinalIgnoreCase)
              && !string.IsNullOrWhiteSpace(sms.ApiKey)
              && string.Equals(sms.BaseUrl.TrimEnd('/'),"https://api.kavenegar.com/v1",StringComparison.Ordinal);
    }

    public async Task<bool> SendAsync(string kind,string destination,string code,bool oldChannel,CancellationToken ct)
    {
        if(!CanSend(kind,destination)) return false;
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var text=oldChannel
            ? $"Tobe: code {code} to authorize an identity change. If unexpected, do not share it."
            : $"Tobe: code {code} to verify your new identity. Never share it.";
        try
        {
            if(kind=="email")
            {
                var s=smtpOptions.Value;
                using var message=new MailMessage(s.FromAddress,destination,"Tobe identity verification",text);
                using var client=new SmtpClient(s.Host,s.Port) { EnableSsl=true };
                if(!string.IsNullOrWhiteSpace(s.Username)) client.Credentials=new NetworkCredential(s.Username,s.Password??"");
                await client.SendMailAsync(message,timeout.Token);
                return true;
            }
            var sms=smsOptions.Value;
            var form=new Dictionary<string,string> { ["receptor"]="0"+destination[3..],["message"]=text };
            if(!string.IsNullOrWhiteSpace(sms.Sender)) form["sender"]=sms.Sender;
            using var content=new FormUrlEncodedContent(form);
            using var response=await Http.PostAsync("https://api.kavenegar.com/v1/"+Uri.EscapeDataString(sms.ApiKey!.Trim())+"/sms/send.json",content,timeout.Token);
            if(!response.IsSuccessStatusCode) return false;
            using var body=JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
            return body.RootElement.TryGetProperty("return",out var ret)
                && ret.TryGetProperty("status",out var status) && status.TryGetInt32(out var n) && n==200;
        }
        catch(Exception) when(!ct.IsCancellationRequested)
        {
            // Never log the code, destination, provider response or API-key-bearing URL.
            return false;
        }
    }
}
