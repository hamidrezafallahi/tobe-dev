using System.Globalization;
using Common;
using LanguageInstitute.Application.Common.Settings;
using LanguageInstitute.Application.Dtos;
using MediatR;
using Microsoft.Extensions.Options;

namespace LanguageInstitute.Application.Features.InstitutePolicies;

public record GetInstituteFeaturesQuery : IRequest<ServiceResult<InstituteFeaturesDto>>;

public class GetInstituteFeaturesQueryHandler(
    IOptions<BillingOptions> billing,
    IOptions<CertificateOptions> certificates,
    IOptions<SmtpOptions> smtp,
    IOptions<RateLimitingOptions> rateLimiting)
    : IRequestHandler<GetInstituteFeaturesQuery, ServiceResult<InstituteFeaturesDto>>
{
    public const string ConfigSource = "config";

    public Task<ServiceResult<InstituteFeaturesDto>> Handle(
        GetInstituteFeaturesQuery request,
        CancellationToken cancellationToken)
    {
        var b = billing.Value;
        var c = certificates.Value;
        var s = smtp.Value;
        var r = rateLimiting.Value;

        var items = new List<InstituteFeatureItemDto>
        {
            Flag("ActivateOnPay", "Billing:ActivateOnPay", b.ActivateOnPay),
            Flag("OnlineGatewayEnabled", "Billing:OnlineGatewayEnabled", b.OnlineGatewayEnabled),
            Flag("EmailNotifications", "Smtp:Enabled", s.Enabled),
            Flag("RateLimitingEnabled", "RateLimiting:Enabled", r.Enabled),
            Number("CertificateMinAttendancePercent", "Certificates:MinAttendancePercent", c.MinAttendancePercent),
            Number("CertificateMinFinalPercent", "Certificates:MinFinalPercent", c.MinFinalPercent)
        };

        return Task.FromResult(ServiceResult<InstituteFeaturesDto>.Ok(new InstituteFeaturesDto(
            ConfigSource,
            b.ActivateOnPay,
            b.OnlineGatewayEnabled,
            s.Enabled,
            r.Enabled,
            c.MinAttendancePercent,
            c.MinFinalPercent,
            items)));
    }

    private static InstituteFeatureItemDto Flag(string name, string key, bool value)
        => new(name, key, value ? "true" : "false");

    private static InstituteFeatureItemDto Number(string name, string key, int value)
        => new(name, key, value.ToString(CultureInfo.InvariantCulture));
}
