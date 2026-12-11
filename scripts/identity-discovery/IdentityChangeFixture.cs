using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Identity;
using LanguageInstitute.Application.Features.Users;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;
using LanguageInstitute.Infrastructure.Repository;
using LanguageInstitute.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

internal static class IdentityChangeFixture
{
    private const string Password="Fixture#12345";
    private static void Require(bool ok,string name)
    { if(!ok) throw new InvalidOperationException("Identity change fixture failed: "+name); }

    // ONLY fixture delivery: captures codes in memory, never sends or prints them.
    private sealed class CapturedDelivery : IIdentityChallengeDelivery
    {
        public string Old {get;private set;}="";
        public string New {get;private set;}="";
        public bool CanSend(string kind,string destination)=>true;
        public Task<bool> SendAsync(string kind,string destination,string code,bool oldChannel,CancellationToken ct)
        { if(oldChannel) Old=code; else New=code; return Task.FromResult(true); }
    }

    public static async Task RunAsync(string connection)
    {
        var cs=new NpgsqlConnectionStringBuilder(connection);
        Require(cs.Host=="127.0.0.1" && cs.Database=="tobe_identity_restore_fixture" && cs.Username=="postgres","isolated target");
        var capture=new CapturedDelivery();
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{
            ["IdentityChange:Enabled"]="true",
            ["UserLifecycle:HardDeleteEnabled"]="true",
            ["IdentityChange:ChallengeKey"]=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
            ["Jwt:Key"]=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
            ["Jwt:Issuer"]="fixture",["Jwt:Audience"]="fixture"
        }).Build();
        var services=new ServiceCollection();
        services.AddLogging();services.AddSingleton<IConfiguration>(config);
        services.AddDbContext<AppDbContext>(o=>o.UseNpgsql(connection));
        services.AddScoped<IUnitOfWork,UnitOfWork>();
        services.AddScoped<IUserRepository,UserRepository>();
        services.AddScoped<IRoleRepository,RoleRepository>();
        services.AddScoped<IAuditLogRepository,AuditLogRepository>();
        services.AddScoped<IRefreshTokenRepository,RefreshTokenRepository>();
        services.AddScoped<IUserManagementWriteScope,UserManagementWriteScope>();
        services.AddScoped<IPasswordHasherService,PasswordHasherService>();
        services.AddScoped<IJwtService,JwtService>();
        services.AddSingleton<LanguageInstitute.Application.Common.Identity.LoginAttemptGate>();
        services.AddScoped<IdentityChangeStore>();
        services.AddScoped<IIdentityReservationStore>(p=>p.GetRequiredService<IdentityChangeStore>());
        services.AddScoped<IIdentityChangeService,IdentityChangeService>();
        services.AddScoped<IUserLifecycleService,UserLifecycleService>();
        services.AddSingleton<IIdentityChallengeDelivery>(capture);
        await using var root=services.BuildServiceProvider(true);
        int actor,target,other,emailTarget;
        const string original="change-target@example.invalid",newEmail="changed-email@example.invalid",phone="+989121234569";
        await using(var scope=root.CreateAsyncScope())
        {
            var p=scope.ServiceProvider;var db=p.GetRequiredService<AppDbContext>();
            Require(await db.Set<User>().IgnoreQueryFilters().CountAsync()==14,"expected authorization fixture rows");
            var roles=await db.Set<Role>().ToDictionaryAsync(r=>r.Name,r=>r.Id);
            var hash=p.GetRequiredService<IPasswordHasherService>();
            User Add(string email,string role)
            {
                var u=User.Create(email,"temp","Synthetic challenge user",roles[role]);
                u.SetPasswordHash(hash.HashPassword(u,Password));db.Set<User>().Add(u);return u;
            }
            var a=Add("change-actor@example.invalid","Developer");
            var t=Add(original,"Student");
            var o=Add("change-other@example.invalid","Student");
            var e=Add("change-email@example.invalid","Student");
            await db.SaveChangesAsync();(actor,target,other,emailTarget)=(a.Id,t.Id,o.Id,e.Id);
        }
        async Task<T> Run<T>(Func<IServiceProvider,Task<T>> action)
        { await using var scope=root.CreateAsyncScope();return await action(scope.ServiceProvider); }
        async Task<ServiceResponse> Login(string id)
            => await Run(async p=> (ServiceResponse)await new LoginCommandHandler(p.GetRequiredService<IUnitOfWork>(),
                p.GetRequiredService<IPasswordHasherService>(),p.GetRequiredService<IJwtService>(),
                p.GetRequiredService<IUserManagementWriteScope>(),p.GetRequiredService<IIdentityReservationStore>(),p.GetRequiredService<LanguageInstitute.Application.Common.Identity.LoginAttemptGate>())
                .Handle(new LoginCommand(id,Password),default));
        var oldLogin=await Login(original);Require(oldLogin.IsSuccess,"initial email login");
        Require((await Login(phone)).StatusCode==401,"unverified phone rejected");
        var ticket=await Run(p=>p.GetRequiredService<IIdentityChangeService>().StartAsync(actor,target,"phone","۰۹۱۲۱۲۳۴۵۶۹",Password,default));
        Require(ticket.IsSuccess && ticket.Data is not null && capture.Old.Length==8 && capture.New.Length==8,"dual delivery");
        var request=ticket.Data!.RequestId;
        var pending=await Run(p=>p.GetRequiredService<IIdentityChangeService>().PendingAsync(target,default));
        Require(pending.IsSuccess && pending.Data?.RequestId==request,"target pending discovery");
        var duplicate=await Run(p=>new CreateUserCommandHandler(p.GetRequiredService<IUnitOfWork>(),p.GetRequiredService<IPasswordHasherService>(),
            p.GetRequiredService<IUserManagementWriteScope>(),p.GetRequiredService<IIdentityReservationStore>())
            .Handle(new CreateUserCommand("change-duplicate@example.invalid",Password,"Denied","Student",phone,actor),default));
        Require(duplicate.StatusCode==409,"pending reservation blocks create");
        async Task<ServiceResponse> Confirm(int who,string oldCode,string newCode,Guid id)
            => await Run(async p=>(ServiceResponse)await p.GetRequiredService<IIdentityChangeService>().ConfirmAsync(who,id,Password,oldCode,newCode,default));
        Require((await Confirm(other,capture.Old,capture.New,request)).StatusCode==403,"wrong target");
        Require((await Confirm(target,capture.New,capture.New,request)).StatusCode==403,"wrong old proof");
        Require((await Login(phone)).StatusCode==401,"no change before verification");
        Require((await Confirm(target,capture.Old,capture.New,request)).IsSuccess,"confirmed phone change");
        Require((await Confirm(target,capture.Old,capture.New,request)).StatusCode==403,"one-use");
        await Run(async p=>{
            var db=p.GetRequiredService<AppDbContext>();
            Require(await db.Set<User>().AnyAsync(u=>u.Id==target && u.Phone==phone),"phone persisted");
            Require(await db.Set<RefreshToken>().AnyAsync(t=>t.UserId==target && t.IsRevoked)
                && !await db.Set<RefreshToken>().AnyAsync(t=>t.UserId==target && !t.IsRevoked),"old refresh revoked");
            Require(await db.Set<AuditLog>().AnyAsync(a=>a.EntityId==target && a.Action=="IdentityChangeConfirmed"),"atomic audit");
            return true;
        });
        Require((await Login("09121234569")).IsSuccess,"verified phone login");
        var emailTicket=await Run(p=>p.GetRequiredService<IIdentityChangeService>().StartAsync(actor,emailTarget,"email",newEmail,Password,default));
        Require(emailTicket.IsSuccess && emailTicket.Data is not null,"email challenge");
        Require((await Confirm(emailTarget,capture.Old,capture.New,emailTicket.Data!.RequestId)).IsSuccess,"email change");
        Require((await Login("change-email@example.invalid")).StatusCode==401 && (await Login(newEmail)).IsSuccess,"new email login only");
        Console.WriteLine("T03_VERIFIED_CHANGE_T04_LOGIN_COMPLETE: dual-channel proof, pending conflict, replay, atomic audit/revocation, phone/email login");
        // Test actual hard-delete service only on synthetic rows in the isolated restored database.
        // "other" has no protected references. Target has a deliberately added audit actor reference.
        await Run(async p=>{
            var db=p.GetRequiredService<AppDbContext>();
            db.AuditLogs.Add(AuditLog.Create("SyntheticProtectedHistory","User",target,target));
            await db.SaveChangesAsync();
            return true;
        });
        async Task<ServiceResponse> SoftDelete(int id) => await Run(async p=>(ServiceResponse)
            await new DeleteUserCommandHandler(p.GetRequiredService<IUnitOfWork>(),p.GetRequiredService<IUserManagementWriteScope>())
            .Handle(new DeleteUserCommand(id,actor),default));
        async Task<ServiceResponse> HardDelete(int id,bool confirmed) => await Run(async p=>(ServiceResponse)
            await p.GetRequiredService<IUserLifecycleService>().HardDeleteAsync(actor,id,confirmed,Password,default));
        Require((await SoftDelete(other)).IsSuccess,"soft delete disposable account");
        Require((await SoftDelete(target)).IsSuccess,"soft delete protected account");
        Require((await HardDelete(other,false)).StatusCode==403,"explicit confirmation");
        Require((await HardDelete(target,true)).StatusCode==409,"protected audit actor");
        Require((await HardDelete(other,true)).IsSuccess,"permanent delete without dependencies");
        await Run(async p=>{
            var db=p.GetRequiredService<AppDbContext>();
            Require(!await db.Set<User>().IgnoreQueryFilters().AnyAsync(u=>u.Id==other),"physical row removed");
            Require(await db.Set<User>().IgnoreQueryFilters().AnyAsync(u=>u.Id==target && u.IsDeleted),"protected row retained");
            Require(await db.Set<AuditLog>().AnyAsync(a=>a.EntityId==other && a.Action=="UserHardDeleted"),"permanent delete audit");
            return true;
        });
        Console.WriteLine("T05_HARD_DELETE_ISOLATED_COMPLETE: protected row retained; clean row removed; audit committed");
    }
}
