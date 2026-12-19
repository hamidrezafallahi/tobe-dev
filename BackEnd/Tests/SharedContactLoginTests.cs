using System.IdentityModel.Tokens.Jwt;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Identity;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

public sealed class SharedContactLoginTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory factory;
    public SharedContactLoginTests(InstituteApiFactory factory) => this.factory = factory;

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Shared_contact_requires_exactly_one_password_match(bool samePassword, bool sharedEmail)
    {
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasherService>();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var role = await db.Roles.FirstAsync(r => r.Name == "Student");
        var suffix = Guid.NewGuid().ToString("N");
        // Distinct valid test numbers keep the cases independent while sharing within each pair.
        var phone = sharedEmail ? (samePassword ? "+12025550144" : "+12025550145")
            : samePassword ? "+12025550142" : "+12025550143";
        var email = $"a-{suffix}@example.com";
        var first = User.Create(email, "temporary", "First", "account", role.Id,
            phone, username: $"first.{suffix}", isForeignNational: true);
        var second = User.Create(sharedEmail ? email : $"b-{suffix}@example.com", "temporary", "Second", "account", role.Id,
            phone, username: $"second.{suffix}", isForeignNational: true);
        first.SetPasswordHash(hasher.HashPassword(first, "First#Password123"));
        var secondPassword = samePassword ? "First#Password123" : "Second#Password123";
        second.SetPasswordHash(hasher.HashPassword(second, secondPassword));
        db.Users.AddRange(first, second);
        await db.SaveChangesAsync();

        var contact = sharedEmail ? email : phone;
        var result = await sender.Send(new LoginCommand(contact, secondPassword));
        if (samePassword)
            Assert.False(result.IsSuccess);
        else
        {
            Assert.True(result.IsSuccess);
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(result.Data!.AccessToken);
            Assert.Equal(second.Id.ToString(), jwt.Subject);
        }

        // A unique username resolves even the shared-password case to the immutable user ID.
        var unique = await sender.Send(new LoginCommand(first.Username!, "First#Password123"));
        Assert.True(unique.IsSuccess);
        Assert.Equal(first.Id.ToString(), new JwtSecurityTokenHandler().ReadJwtToken(unique.Data!.AccessToken).Subject);
        Assert.False((await sender.Send(new LoginCommand(contact, "Wrong#Password123"))).IsSuccess);
    }
}
