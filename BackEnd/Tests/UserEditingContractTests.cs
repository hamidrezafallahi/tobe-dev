using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.Controllers;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LanguageInstitute.Tests;

public class UserEditingContractTests : IClassFixture<InstituteApiFactory>
{
    private readonly InstituteApiFactory _factory;
    private readonly HttpClient _client;
    private const string Password = "Account#12345";
    private static int _phoneSequence = 100;

    public UserEditingContractTests(InstituteApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> Login(string email, string password = Password)
    {
        using var r=await _client.PostAsJsonAsync("/api/Identity/login", new { email, password });
        r.EnsureSuccessStatusCode();
        using var doc=JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;
    }
    private Task<string> Director() => Login("director@institute.local", "ChangeMe!123");
    private Task<string> Developer() => Login("developer@institute.local", "ChangeMe!123");

    private async Task<HttpResponseMessage> Send(string? token, HttpMethod method, string path, object? body = null)
    {
        using var req=new HttpRequestMessage(method,path);
        if(token is not null) req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
        if(body is not null) req.Content=body is string json
            ? new StringContent(json,Encoding.UTF8,"application/json") : JsonContent.Create(body);
        return await _client.SendAsync(req);
    }

    private async Task<(int Id,string Email,string? Phone)> Create(string token,string role="Student",string? phone=null)
    {
        var email=$"edit-{Guid.NewGuid():N}@institute.local";
        if (phone is not null) phone = $"+1202555{Interlocked.Increment(ref _phoneSequence):D4}";
        using var r=await Send(token,HttpMethod.Post,"/api/Users",new
{
    email,
    password = Password,
    firstName = "Original",
    lastName = "Fixture",
    role,
    phone,
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}"});
        r.EnsureSuccessStatusCode();
        using var doc=JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return (doc.RootElement.GetProperty("data").GetProperty("id").GetInt32(),email,phone);
    }
    private async Task<JsonElement> Get(string token,int id)
    {
        using var r=await Send(token,HttpMethod.Get,$"/api/Users/{id}");
        r.EnsureSuccessStatusCode();
        using var doc=JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("data").Clone();
    }
    private async Task Check(string? token,int id,object body,HttpStatusCode status)
    {
        using var r=await Send(token,HttpMethod.Put,$"/api/Users/{id}",body);
        Assert.Equal(status,r.StatusCode);
    }

    [Theory]
    [InlineData("0123456789", true)]
    [InlineData("۰۱۲۳۴۵۶۷۸۹", true)]
    [InlineData("٠١٢٣٤٥٦٧٨٩", true)]
    [InlineData("0123456780", false)]
    [InlineData("1111111111", false)]
    [InlineData("123456789", false)]
    public void National_code_checksum_contract(string raw, bool valid)
    {
        var result = LanguageInstitute.Application.Common.Identity.LoginNamePolicy.Username(raw, false);
        Assert.Equal(valid, result.State == LanguageInstitute.Application.Common.Identity.IdentityValueState.Valid);
        if (valid) Assert.Equal("0123456789", result.Canonical);
    }

    [Fact]
    public async Task Admin_create_national_code_and_foreign_username_are_persisted_and_authenticate()
    {
        var director = await Director();
        var email = $"national-{Guid.NewGuid():N}@institute.local";
        async Task<HttpResponseMessage> Add(string address, bool foreign, string username)
            => await Send(director, HttpMethod.Post, "/api/Users", new
{
    email = address,
    password = Password,
    firstName = "Synthetic",
    lastName = "identity fixture",
    role = "Student",
    isForeignNational = foreign,
    username
});
        using var invalid = await Add(email, false, "0123456780");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var created = await Add(email, false, "۰۱۲۳۴۵۶۷۸۹");
        created.EnsureSuccessStatusCode();
        using var response = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = response.RootElement.GetProperty("data").GetProperty("id").GetInt32();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.Set<User>().SingleAsync(u => u.Id == id);
            Assert.Equal("0123456789", row.Username);
            Assert.Equal(false, row.IsForeignNational);
        }
        using var login = await Send(null, HttpMethod.Post, "/api/Identity/login", new { identifier="۰۱۲۳۴۵۶۷۸۹", password=Password });
        login.EnsureSuccessStatusCode();
        using var duplicate = await Add($"dup-{Guid.NewGuid():N}@institute.local", false, "0123456789");
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var invalidForeign = await Add($"foreign-invalid-{Guid.NewGuid():N}@institute.local", true, "0123456789");
        Assert.Equal(HttpStatusCode.BadRequest, invalidForeign.StatusCode);
        var foreignName = $"foreign.{Guid.NewGuid():N}";
        using var foreign = await Add($"foreign-{Guid.NewGuid():N}@institute.local", true, foreignName.ToUpperInvariant());
        foreign.EnsureSuccessStatusCode();
        using var foreignLogin = await Send(null, HttpMethod.Post, "/api/Identity/login", new { identifier=foreignName, password=Password });
        foreignLogin.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Login_identity_edit_requires_role_and_revokes_sessions_without_directory_exposure()
    {
        var director = await Director();
        var target = await Create(director);
        var oldName = $"first.{Guid.NewGuid():N}";
        var newName = $"next.{Guid.NewGuid():N}";
        await Check(director, target.Id, new { isForeignNational=true, username=oldName }, HttpStatusCode.OK);
        var stale = await Login(oldName);
        using var denied = await Send(stale, HttpMethod.Get, $"/api/Users/{target.Id}/login-identity");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using var read = await Send(director, HttpMethod.Get, $"/api/Users/{target.Id}/login-identity");
        read.EnsureSuccessStatusCode();
        using var body = JsonDocument.Parse(await read.Content.ReadAsStringAsync());
        Assert.Equal(oldName, body.RootElement.GetProperty("data").GetProperty("username").GetString());
        Assert.False((await Get(director, target.Id)).TryGetProperty("username", out _));
        await Check(director, target.Id, new { isForeignNational=true, username=newName }, HttpStatusCode.OK);
        using var me = await Send(stale, HttpMethod.Get, "/api/Identity/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        using var oldLogin = await Send(null, HttpMethod.Post, "/api/Identity/login", new { identifier=oldName, password=Password });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);
        Assert.NotEmpty(await Login(newName));
        await Check(director, target.Id, new { username=(string?)null }, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Email_less_accounts_login_independently_and_legacy_accounts_cannot_lose_last_login()
    {
        var director = await Director();
        var name1 = $"first.{Guid.NewGuid():N}";
        var name2 = $"second.{Guid.NewGuid():N}";
        async Task<int> Add(string username)
        {
            using var r=await Send(director,HttpMethod.Post,"/api/Users",new
{
    email = (string? )null,
    password = Password,
    firstName = "Optional",
    lastName = "email fixture",
    role = "Student",
    phone = "+12025550129",
    isForeignNational = true,
    username
});
            r.EnsureSuccessStatusCode();
            using var doc=JsonDocument.Parse(await r.Content.ReadAsStringAsync());
            return doc.RootElement.GetProperty("data").GetProperty("id").GetInt32();
        }
        var a=await Add(name1); var b=await Add(name2);
        Assert.NotEqual(a,b);
        Assert.NotEmpty(await Login(name1)); Assert.NotEmpty(await Login(name2));
        using var shared=await Send(null,HttpMethod.Post,"/api/Identity/login",new { identifier="+12025550129",password=Password });
        Assert.Equal(HttpStatusCode.Unauthorized,shared.StatusCode);
        // Explicitly seed a historical account; the production creation API now requires identity.
        var legacyEmail=$"legacy-{Guid.NewGuid():N}@institute.local";
        int legacyId;
        using (var seedScope=_factory.Services.CreateScope())
        {
            var seedDb=seedScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var roleId=await seedDb.Set<Role>().Where(r=>r.Name=="Student").Select(r=>r.Id).SingleAsync();
            var legacyUser=User.Create(legacyEmail, "temp", "Legacy", "fixture", roleId, phone: "+12025550123");
            var hasher=seedScope.ServiceProvider.GetRequiredService<LanguageInstitute.Application.Common.Interfaces.IPasswordHasherService>();
            legacyUser.SetPasswordHash(hasher.HashPassword(legacyUser,Password));
            seedDb.Set<User>().Add(legacyUser);
            await seedDb.SaveChangesAsync();
            legacyId=legacyUser.Id;
        }
        var legacy=(Id:legacyId,Email:legacyEmail);
        await Check(director,legacy.Id,new { email=(string?)null },HttpStatusCode.BadRequest);
        Assert.NotEmpty(await Login(legacy.Email));
        var newName=$"legacy.{Guid.NewGuid():N}";
        var stale=await Login(legacy.Email);
        await Check(director,legacy.Id,new { email=(string?)null,isForeignNational=true,username=newName },HttpStatusCode.OK);
        using var oldSession=await Send(stale,HttpMethod.Get,"/api/Identity/me");
        Assert.Equal(HttpStatusCode.Unauthorized,oldSession.StatusCode);
        using var oldLogin=await Send(null,HttpMethod.Post,"/api/Identity/login",new { identifier=legacy.Email,password=Password });
        Assert.Equal(HttpStatusCode.Unauthorized,oldLogin.StatusCode);
        Assert.NotEmpty(await Login(newName));
        using var scope=_factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(3,await db.Set<User>().CountAsync(u=>(u.Id==a || u.Id==b || u.Id==legacy.Id) && u.Email==null));
        Assert.Equal("",(await Get(director,a)).GetProperty("email").GetString());
        using var deleted=await Send(director,HttpMethod.Delete,$"/api/Users/{a}");
        deleted.EnsureSuccessStatusCode();
        using var restore=await Send(director,HttpMethod.Post,$"/api/Users/lifecycle/{a}/restore");
        restore.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Public_registration_with_valid_username_can_omit_email_but_not_both()
    {
        var username=$"public.{Guid.NewGuid():N}";
        using var missing=await Send(null,HttpMethod.Post,"/api/Identity/register",new
{
    password = Password,
    firstName = "Fixture",
    lastName = "Fixture"
});
        Assert.Equal(HttpStatusCode.BadRequest,missing.StatusCode);
        using var legacyEmailOnly=await Send(null,HttpMethod.Post,"/api/Identity/register",new
{
    email = $"legacy-{Guid.NewGuid():N}@institute.local",
    password = Password,
    firstName = "Fixture",
    lastName = "Fixture"
});
        Assert.Equal(HttpStatusCode.BadRequest,legacyEmailOnly.StatusCode);
        using var registered=await Send(null,HttpMethod.Post,"/api/Identity/register",new
{
    password = Password,
    firstName = "Fixture",
    lastName = "Fixture",
    isForeignNational = true,
    username
});
        registered.EnsureSuccessStatusCode();
        Assert.NotEmpty(await Login(username));
    }

    [Fact]
    public async Task Public_registration_validates_iranian_code_and_accepts_international_phone()
    {
        using var bad=await Send(null,HttpMethod.Post,"/api/Identity/register",new
{
    password = Password,
    firstName = "Fixture",
    lastName = "Fixture",
    isForeignNational = false,
    username = "0234567890",
    phone = "+12025550123"
});
        Assert.Equal(HttpStatusCode.BadRequest,bad.StatusCode);
        // Synthetic checksum-valid value (distinct from the administrative test).
        const string nationalCode="0234567891";
        // Compute check digit independently from the first nine digits for the fixture.
        var prefix=nationalCode[..9];
        int sum=prefix.Select((c,i)=>(c-'0')*(10-i)).Sum();
        int remainder=sum%11;
        string valid=prefix+(remainder<2?remainder:11-remainder);
        using var registered=await Send(null,HttpMethod.Post,"/api/Identity/register",new
{
    password = Password,
    firstName = "Fixture",
    lastName = "Fixture",
    isForeignNational = false,
    username = valid,
    phone = "+1 (202) 555-0123"
});
        registered.EnsureSuccessStatusCode();
        Assert.NotEmpty(await Login(valid));
        using var duplicate=await Send(null,HttpMethod.Post,"/api/Identity/register",new
{
    password = Password,
    firstName = "Another",
    lastName = "fixture",
    isForeignNational = false,
    username = valid
});
        Assert.Equal(HttpStatusCode.BadRequest,duplicate.StatusCode);
        using var scope=_factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row=await db.Set<User>().SingleAsync(u=>u.Username==valid);
        Assert.Equal("+12025550123",row.Phone);
        Assert.Null(row.Email);
        Assert.Equal("Student",(await db.Set<Role>().SingleAsync(r=>r.Id==row.RoleId)).Name);
    }

    [Fact]
    public async Task Admin_create_requires_identity_even_with_email()
    {
        var director=await Director();
        using var rejected=await Send(director,HttpMethod.Post,"/api/Users",new
{
    email = $"missing-{Guid.NewGuid():N}@institute.local",
    password = Password,
    firstName = "Fixture",
    lastName = "Fixture",
    role = "Student"
});
        Assert.Equal(HttpStatusCode.BadRequest,rejected.StatusCode);
    }

    [Fact]
    public async Task Public_registration_is_open_without_configuration_and_cannot_assign_privileged_role()
    {
        // Standard fixture has no registration feature flag.
        var name=$"public.{Guid.NewGuid():N}";
        using var response=await Send(null,HttpMethod.Post,"/api/Identity/register",new
{
    firstName = "Fixture",
    lastName = "Fixture",
    password = Password,
    isForeignNational = true,
    username = name,
    role = "Director",
    isActive = true
});
        response.EnsureSuccessStatusCode();
        using var payload=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrEmpty(payload.RootElement.GetProperty("data").GetProperty("accessToken").GetString()));
        using var scope=_factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var user=await db.Set<User>().Include(u=>u.Role).SingleAsync(u=>u.Username==name);
        Assert.Equal("Student",user.Role.Name);
        Assert.Null(user.Email);
    }

    [Fact]
    public void Dto_distinguishes_omission_null_and_false_and_disallows_presence_spoofing()
    {
        var options=new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var omitted=JsonSerializer.Deserialize<UpdateUserRequest>("{}",options)!;
        Assert.False(omitted.PhoneSpecified); Assert.False(omitted.EmailSpecified);
        Assert.False(omitted.IsActiveSpecified); Assert.False(omitted.FirstNameSpecified); Assert.False(omitted.LastNameSpecified);
        var explicitFields=JsonSerializer.Deserialize<UpdateUserRequest>(
            "{\"phone\":null,\"email\":null,\"firstName\":null,\"lastName\":null,\"isActive\":false,\"phoneSpecified\":false}",options)!;
        Assert.True(explicitFields.PhoneSpecified); Assert.Null(explicitFields.Phone);
        Assert.True(explicitFields.EmailSpecified); Assert.Null(explicitFields.Email);
        Assert.True(explicitFields.FirstNameSpecified); Assert.Null(explicitFields.FirstName);
        Assert.True(explicitFields.LastNameSpecified); Assert.Null(explicitFields.LastName);
        Assert.True(explicitFields.IsActiveSpecified); Assert.Equal(false,explicitFields.IsActive);
    }

    [Fact]
    public async Task Omitted_fields_preserve_state_and_phone_legacy_echo_is_compatible()
    {
        var director=await Director(); var target=await Create(director,phone:"09121234567");
        await Check(director,target.Id,new
{
    firstName = "Renamed",
    lastName = "Fixture"
},HttpStatusCode.OK);
        var u=await Get(director,target.Id);
        Assert.True(u.GetProperty("isActive").GetBoolean());
        Assert.Equal(target.Phone,u.GetProperty("phone").GetString());
        Assert.Equal(target.Email,u.GetProperty("email").GetString());
        await Check(director,target.Id,new
{
    firstName = "Legacy",
    lastName = "Fixture",
    phone = target.Phone,
    role = "Student",
    isActive = true,
    newPassword = (string? )null
},HttpStatusCode.OK);
        await Check(director,target.Id,new { isActive=false },HttpStatusCode.OK);
        await Check(director,target.Id,new
{
    firstName = "Inactive",
    lastName = "remains"
},HttpStatusCode.OK);
        Assert.False((await Get(director,target.Id)).GetProperty("isActive").GetBoolean());
    }

    [Theory]
    [InlineData("{\"phone\":\"invalid\",\"fullName\":\"Must not change\"}",HttpStatusCode.BadRequest)]
    [InlineData("{\"email\":\"invalid\",\"isActive\":false}",HttpStatusCode.BadRequest)]
    [InlineData("{\"fullName\":null}",HttpStatusCode.BadRequest)]
    [InlineData("{\"isActive\":null}",HttpStatusCode.BadRequest)]
    public async Task Invalid_fields_fail_without_partial_edits(string json,HttpStatusCode status)
    {
        var director=await Director();var target=await Create(director,phone:"fixture");
        await Check(director,target.Id,json,status);
        var u=await Get(director,target.Id);
        Assert.Equal("Original",u.GetProperty("fullName").GetString());
        Assert.Equal("Student",u.GetProperty("role").GetString());
        Assert.True(u.GetProperty("isActive").GetBoolean());
        Assert.Equal(target.Phone,u.GetProperty("phone").GetString());
        Assert.Equal(target.Email,u.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Staff_edits_contacts_and_password_together_without_otp()
    {
        var director=await Director();
        var staff=await Create(director,"Staff");
        var actor=await Login(staff.Email);
        var target=await Create(director,phone:"fixture");
        var oldToken=await Login(target.Email);
        var email=$"updated-{Guid.NewGuid():N}@institute.local";
        var phone=$"+1202555{Interlocked.Increment(ref _phoneSequence):D4}";
        const string password="Replacement#12345";
        await Check(actor,target.Id,new
{
    firstName = "Changed",
    lastName = "Fixture",
    email,
    phone,
    newPassword = password
},HttpStatusCode.OK);
        var changed=await Get(actor,target.Id);
        Assert.Equal(target.Id,changed.GetProperty("id").GetInt32());
        Assert.Equal(email,changed.GetProperty("email").GetString());
        Assert.Equal(phone,changed.GetProperty("phone").GetString());
        Assert.Equal("Changed",changed.GetProperty("fullName").GetString());
        using var stale=await Send(oldToken,HttpMethod.Get,"/api/Identity/me");
        Assert.Equal(HttpStatusCode.Unauthorized,stale.StatusCode);
        using var oldEmail=await Send(null,HttpMethod.Post,"/api/Identity/login",new { identifier=target.Email,password });
        Assert.Equal(HttpStatusCode.Unauthorized,oldEmail.StatusCode);
        using var oldPassword=await Send(null,HttpMethod.Post,"/api/Identity/login",new { identifier=email,password=Password });
        Assert.Equal(HttpStatusCode.Unauthorized,oldPassword.StatusCode);
        Assert.NotEmpty(await Login(email,password));
        using var phoneLogin=await Send(null,HttpMethod.Post,"/api/Identity/login",new { identifier=phone,password });
        phoneLogin.EnsureSuccessStatusCode();
        await Check(actor,target.Id,new { phone=(string?)null },HttpStatusCode.OK);
        Assert.Equal(JsonValueKind.Null,(await Get(actor,target.Id)).GetProperty("phone").ValueKind);
    }

    [Fact]
    public async Task Duplicate_email_rejects_entire_update_but_shared_phone_is_allowed()
    {
        var director=await Director();
        var target=await Create(director,phone:"fixture");
        var other=await Create(director,phone:"fixture");
        await Check(director,target.Id,new
{
    email = other.Email,
    firstName = "Denied",
    lastName = "Fixture",
    newPassword = "Replacement#12345"
},HttpStatusCode.Conflict);
        var row=await Get(director,target.Id);
        Assert.Equal(target.Email,row.GetProperty("email").GetString());
        Assert.Equal(target.Phone,row.GetProperty("phone").GetString());
        Assert.Equal("Original",row.GetProperty("fullName").GetString());
        Assert.NotEmpty(await Login(target.Email));
        await Check(director,target.Id,new { phone=other.Phone },HttpStatusCode.OK);
        Assert.Equal(other.Phone,(await Get(director,target.Id)).GetProperty("phone").GetString());
        using var shared=await Send(null,HttpMethod.Post,"/api/Identity/login",new { identifier=other.Phone,password=Password });
        Assert.Equal(HttpStatusCode.Unauthorized,shared.StatusCode);
    }

    [Fact]
    public async Task Renamed_bootstrap_user_is_not_recreated_at_startup()
    {
        using var factory=new InstituteApiFactory();
        using var client=factory.CreateClient();
        using var login=await client.PostAsJsonAsync("/api/Identity/login",new { email="director@institute.local",password="ChangeMe!123" });
        login.EnsureSuccessStatusCode();
        using var doc=JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",doc.RootElement.GetProperty("data").GetProperty("accessToken").GetString());
        int id,count;
        using(var scope=factory.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
            id=await db.Set<User>().Where(u=>u.Email=="staff@institute.local").Select(u=>u.Id).SingleAsync();
            count=await db.Set<User>().IgnoreQueryFilters().CountAsync();
        }
        using var update=await client.PutAsJsonAsync($"/api/Users/{id}",new { email="renamed-staff@example.invalid" });
        update.EnsureSuccessStatusCode();
        await DatabaseInitializer.InitializeAsync(factory.Services);
        using(var scope=factory.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(count,await db.Set<User>().IgnoreQueryFilters().CountAsync());
            Assert.False(await db.Set<User>().IgnoreQueryFilters().AnyAsync(u=>u.Email=="staff@institute.local"));
            Assert.True(await db.Set<User>().AnyAsync(u=>u.Id==id && u.Email=="renamed-staff@example.invalid"));
        }
    }

    [Theory]
    [InlineData("inactive")]
    [InlineData("deleted")]
    [InlineData("demoted")]
    public async Task Stale_staff_token_cannot_manage_users(string state)
    {
        var director=await Director(); var actor=await Create(director,"Staff"); var target=await Create(director);
        var stale=await Login(actor.Email);
        // Change stored actor state with the authorized admin path; no forged token.
        if(state=="inactive") await Check(director,actor.Id,new { isActive=false },HttpStatusCode.OK);
        else if(state=="demoted") await Check(director,actor.Id,new { role="Student" },HttpStatusCode.OK);
        else { using var del=await Send(director,HttpMethod.Delete,$"/api/Users/{actor.Id}"); del.EnsureSuccessStatusCode(); }
        await Check(stale,target.Id,new
{
    firstName = "Denied",
    lastName = "Fixture"
},HttpStatusCode.Unauthorized);
        using var create=await Send(stale,HttpMethod.Post,"/api/Users",new
{
    email = $"denied-{Guid.NewGuid():N}@institute.local",
    password = Password,
    firstName = "Denied",
    lastName = "Fixture",
    role = "Student"
});
        Assert.Equal(HttpStatusCode.Unauthorized,create.StatusCode);
        using var delete=await Send(stale,HttpMethod.Delete,$"/api/Users/{target.Id}");
        Assert.Equal(HttpStatusCode.Unauthorized,delete.StatusCode);
        Assert.Equal("Original",(await Get(director,target.Id)).GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task Anonymous_staff_and_self_guards_do_not_accept_mixed_payload()
    {
        var director=await Director(); var actor=await Create(director,"Staff");
        var staff=await Login(actor.Email); var target=await Create(director);
        var higher=await Create(director,"Director");
        await Check(null,target.Id,new
{
    firstName = "Denied",
    lastName = "Fixture"
},HttpStatusCode.Unauthorized);
        await Check(staff,higher.Id,new
{
    role = "Student",
    firstName = "Denied",
    lastName = "Fixture"
},HttpStatusCode.Forbidden);
        await Check(staff,target.Id,new
{
    role = "Director",
    firstName = "Denied",
    lastName = "Fixture"
},HttpStatusCode.Forbidden);
        await Check(director,higher.Id,new { role="Developer" },HttpStatusCode.Forbidden);
        Assert.Equal("Original",(await Get(director,target.Id)).GetProperty("fullName").GetString());
        // Director self-management is tested against a separate Director, not the shared seeded account.
        var own=await Login(higher.Email);
        await Check(own,higher.Id,new { role="Student" },HttpStatusCode.Forbidden);
        await Check(own,higher.Id,new { isActive=false },HttpStatusCode.Forbidden);
        await Check(own,higher.Id,new { newPassword="Another#12345" },HttpStatusCode.Forbidden);
        using var del=await Send(own,HttpMethod.Delete,$"/api/Users/{higher.Id}");
        Assert.Equal(HttpStatusCode.Forbidden,del.StatusCode);
    }

    [Fact]
    public async Task Last_active_director_is_reserved()
    {
        // Fresh isolated database avoids dependence on other tests' promoted Directors.
        using var factory=new InstituteApiFactory();
        using var client=factory.CreateClient();
        using var login=await client.PostAsJsonAsync("/api/Identity/login",new { email="developer@institute.local",password="ChangeMe!123" });
        login.EnsureSuccessStatusCode();
        using var doc=JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",doc.RootElement.GetProperty("data").GetProperty("accessToken").GetString());
        int id;
        using(var scope=factory.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var directors=await db.Set<User>().Where(u=>u.Role.Name=="Director" && u.IsActive && !u.IsDeleted).ToListAsync();
            id=Assert.Single(directors).Id;
        }
        using var deactivate=await client.PutAsJsonAsync($"/api/Users/{id}",new { isActive=false });
        Assert.Equal(HttpStatusCode.Conflict,deactivate.StatusCode);
        using var demote=await client.PutAsJsonAsync($"/api/Users/{id}",new { role="Student" });
        Assert.Equal(HttpStatusCode.Conflict,demote.StatusCode);
        using var delete=await client.DeleteAsync($"/api/Users/{id}");
        Assert.Equal(HttpStatusCode.Conflict,delete.StatusCode);
    }

    [Fact]
    public async Task Soft_deleted_email_can_be_reused_and_shared_phone_never_selects_an_account()
    {
        var director=await Director();
        var email=$"reserved-{Guid.NewGuid():N}@institute.local";
        var secondEmail=$"sibling-{Guid.NewGuid():N}@institute.local";
        const string phone="+989121234567";
        async Task<HttpResponseMessage> Add(string address,string? number,string password=Password)
            => await Send(director,HttpMethod.Post,"/api/Users",new
{
    email = address,
    password,
    firstName = "Shared",
    lastName = "contact fixture",
    role = "Student",
    phone = number,
    isForeignNational = true,
    username = $"fixture.{Guid.NewGuid():N}"});
        async Task<int> Id(HttpResponseMessage response)
        {
            response.EnsureSuccessStatusCode();
            using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("data").GetProperty("id").GetInt32();
        }
        using var first=await Add(email,"۰۹۱۲۱۲۳۴۵۶۷");
        var firstId=await Id(first);
        await Check(director,firstId,new { isActive=false },HttpStatusCode.OK);
        using var inactiveEmail=await Add(email.ToUpperInvariant(),null);
        Assert.Equal(HttpStatusCode.Conflict,inactiveEmail.StatusCode);
        using var sibling=await Add(secondEmail,"00989121234567","Sibling#12345");
        var secondId=await Id(sibling);
        using var ambiguous=await Send(null,HttpMethod.Post,"/api/Identity/login",new { identifier=phone,password="Sibling#12345" });
        Assert.Equal(HttpStatusCode.Unauthorized,ambiguous.StatusCode);
        using var deleted=await Send(director,HttpMethod.Delete,$"/api/Users/{firstId}");
        deleted.EnsureSuccessStatusCode();
        using var sole=await Send(null,HttpMethod.Post,"/api/Identity/login",new { identifier=phone,password="Sibling#12345" });
        sole.EnsureSuccessStatusCode();
        using var replacement=await Add(email.ToUpperInvariant(),phone,"Replacement#12345");
        var replacementId=await Id(replacement);
        Assert.NotEqual(firstId,replacementId);
        using var blockedRestore=await Send(director,HttpMethod.Post,$"/api/Users/lifecycle/{firstId}/restore");
        Assert.Equal(HttpStatusCode.Conflict,blockedRestore.StatusCode);
        using var publicSibling=await Send(null,HttpMethod.Post,"/api/Identity/register",new
{
    email = $"public-{Guid.NewGuid():N}@institute.local",
    password = Password,
    firstName = "Fixture",
    lastName = "Fixture",
    phone = "09121234567",
    isForeignNational = true,
    username = $"public.{Guid.NewGuid():N}"});
        publicSibling.EnsureSuccessStatusCode();
        using var publicConflict=await Send(null,HttpMethod.Post,"/api/Identity/register",new
{
    email,
    password = Password,
    firstName = "Fixture",
    lastName = "Fixture",
    phone = "09121234567",
    isForeignNational = true,
    username = $"public.{Guid.NewGuid():N}"});
        Assert.Equal(HttpStatusCode.BadRequest,publicConflict.StatusCode);
        using var oldLogin=await Send(null,HttpMethod.Post,"/api/Identity/login",new { identifier=email,password=Password });
        Assert.Equal(HttpStatusCode.Unauthorized,oldLogin.StatusCode);
        Assert.NotEmpty(await Login(email,"Replacement#12345"));
        using var stillAmbiguous=await Send(null,HttpMethod.Post,"/api/Identity/login",new { identifier=phone,password="Replacement#12345" });
        Assert.Equal(HttpStatusCode.Unauthorized,stillAmbiguous.StatusCode);
        using var scope=_factory.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await db.Set<User>().IgnoreQueryFilters().AnyAsync(u=>u.Id==firstId && u.IsDeleted));
        Assert.True(await db.Set<User>().AnyAsync(u=>u.Id==secondId && u.Phone==phone));
    }

    [Fact]
    public async Task Password_authenticated_phone_login_and_logout_without_verification_endpoint()
    {
        var director=await Director();var target=await Create(director,phone:"fixture");
        using var phoneLogin=await Send(null,HttpMethod.Post,"/api/Identity/login",new { identifier=target.Phone,password=Password });
        phoneLogin.EnsureSuccessStatusCode();
        using var body=JsonDocument.Parse(await phoneLogin.Content.ReadAsStringAsync());
        var token=body.RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;
        using var pending=await Send(token,HttpMethod.Get,"/api/Identity/changes/pending");
        Assert.Equal(HttpStatusCode.NotFound,pending.StatusCode);
        using var logout=await Send(token,HttpMethod.Post,"/api/Identity/logout");
        logout.EnsureSuccessStatusCode();
        using var me=await Send(token,HttpMethod.Get,"/api/Identity/me");
        Assert.Equal(HttpStatusCode.Unauthorized,me.StatusCode);
    }

    [Fact]
    public async Task Refresh_rotation_hashes_secrets_and_replay_revokes_successor()
    {
        var director=await Director();var target=await Create(director);
        using var first=await Send(null,HttpMethod.Post,"/api/Identity/login",new { identifier=target.Email,password=Password });
        first.EnsureSuccessStatusCode();
        using var data=JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        var raw=data.RootElement.GetProperty("data").GetProperty("refreshToken").GetString()!;
        using(var scope=_factory.Services.CreateScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.Set<LanguageInstitute.Domain.Entities.RefreshToken>().AnyAsync(t=>t.Token==raw));
        }
        using var rotated=await Send(null,HttpMethod.Post,"/api/Identity/refresh",new { refreshToken=raw });
        rotated.EnsureSuccessStatusCode();
        using var newer=JsonDocument.Parse(await rotated.Content.ReadAsStringAsync());
        var access=newer.RootElement.GetProperty("data").GetProperty("accessToken").GetString()!;
        using var replay=await Send(null,HttpMethod.Post,"/api/Identity/refresh",new { refreshToken=raw });
        Assert.Equal(HttpStatusCode.Unauthorized,replay.StatusCode);
        using var me=await Send(access,HttpMethod.Get,"/api/Identity/me");
        Assert.Equal(HttpStatusCode.Unauthorized,me.StatusCode);
    }

    [Fact]
    public async Task Lifecycle_restore_preserves_id_and_requires_explicit_activation()
    {
        var director=await Director();var target=await Create(director,phone:"fixture");
        var stale=await Login(target.Email);
        using var del=await Send(director,HttpMethod.Delete,$"/api/Users/{target.Id}");
        del.EnsureSuccessStatusCode();
        using var list=await Send(director,HttpMethod.Get,"/api/Users/lifecycle?state=deleted");
        list.EnsureSuccessStatusCode();
        using var doc=JsonDocument.Parse(await list.Content.ReadAsStringAsync());
        var item=Assert.Single(doc.RootElement.GetProperty("data").GetProperty("items").EnumerateArray().Where(x=>x.GetProperty("id").GetInt32()==target.Id));
        Assert.True(item.GetProperty("isDeleted").GetBoolean());Assert.False(item.GetProperty("isActive").GetBoolean());
        using var disabled=await Send(director,HttpMethod.Post,$"/api/Users/lifecycle/{target.Id}/hard-delete",new { confirmed=true,currentPassword="ChangeMe!123" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable,disabled.StatusCode);
        using var restore=await Send(director,HttpMethod.Post,$"/api/Users/lifecycle/{target.Id}/restore");
        restore.EnsureSuccessStatusCode();
        var row=await Get(director,target.Id);Assert.False(row.GetProperty("isActive").GetBoolean());
        Assert.Equal(target.Email,row.GetProperty("email").GetString());Assert.Equal(target.Phone,row.GetProperty("phone").GetString());
        using var activate=await Send(director,HttpMethod.Post,$"/api/Users/lifecycle/{target.Id}/activate");
        activate.EnsureSuccessStatusCode();
        using var old=await Send(stale,HttpMethod.Get,"/api/Identity/me");
        Assert.Equal(HttpStatusCode.Unauthorized,old.StatusCode);
        Assert.NotEmpty(await Login(target.Email));
    }
}
