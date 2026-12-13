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

    public static async Task RunAsync(string connection)
    {
        var cs=new NpgsqlConnectionStringBuilder(connection);
        Require(cs.Host=="127.0.0.1" && cs.Database=="tobe_identity_restore_fixture" && cs.Username=="postgres","isolated target");
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{
            ["UserLifecycle:HardDeleteEnabled"]="true",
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
        services.AddScoped<UserLifecycleSql>();
        services.AddScoped<IUserLifecycleService,UserLifecycleService>();
        services.AddScoped<IAuditLogWriter,AuditLogWriter>();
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
                var u=User.Create(email,"temp","Synthetic admin-edit user",roles[role]);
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
        async Task<ServiceResponse> Login(string id,string password=Password)
            => await Run(async p=> (ServiceResponse)await new LoginCommandHandler(p.GetRequiredService<IUnitOfWork>(),
                p.GetRequiredService<IPasswordHasherService>(),p.GetRequiredService<IJwtService>(),
                p.GetRequiredService<IUserManagementWriteScope>(),p.GetRequiredService<LanguageInstitute.Application.Common.Identity.LoginAttemptGate>())
                .Handle(new LoginCommand(id,password),default));
        async Task<ServiceResponse> Edit(int id,string? email,string? mobile,string? password=null)
            => await Run(async p=>(ServiceResponse)await new UpdateUserCommandHandler(p.GetRequiredService<IUnitOfWork>(),
                p.GetRequiredService<IPasswordHasherService>(),p.GetRequiredService<IAuditLogWriter>(),p.GetRequiredService<IUserManagementWriteScope>())
                .Handle(new UpdateUserCommand(id,null,mobile,null,null,password,actor,Email:email),default));
        const string replacement="Replacement#12345";
        Require((await Login(original)).IsSuccess,"initial email login");
        Require((await Login(phone)).StatusCode==401,"unknown phone rejected");
        Require((await Edit(target,newEmail,phone,replacement)).IsSuccess,"direct combined edit without provider configuration");
        await Run(async p=>{
            var db=p.GetRequiredService<AppDbContext>();
            Require(await db.Set<User>().AnyAsync(u=>u.Id==target && u.Phone==phone && u.Email==newEmail),"same user id and new contacts");
            Require(await db.Set<RefreshToken>().AnyAsync(t=>t.UserId==target && t.IsRevoked)
                && !await db.Set<RefreshToken>().AnyAsync(t=>t.UserId==target && !t.IsRevoked),"old refresh revoked");
            Require(await db.Set<AuditLog>().AnyAsync(a=>a.EntityId==target && a.Action=="UserContactChanged"),"atomic audit");
            return true;
        });
        Require((await Edit(emailTarget,newEmail,null)).StatusCode==409,"duplicate email rejected");
        Require((await Login(original,replacement)).StatusCode==401,"old email rejected");
        Require((await Login(newEmail)).StatusCode==401,"old password rejected");
        Require((await Login(newEmail,replacement)).IsSuccess,"new email and password login");
        Require((await Login("09121234569",replacement)).IsSuccess,"canonical phone and password login");
        Require((await Edit(emailTarget,null,phone)).IsSuccess,"shared phone allowed");
        Require((await Login("09121234569",replacement)).StatusCode==401,"ambiguous phone rejected");
        Require((await Login(newEmail,replacement)).IsSuccess,"email login remains independent");
        Console.WriteLine("T03_DIRECT_ADMIN_EDIT_T04_LOGIN_COMPLETE: stable ID, duplicate conflict, atomic audit/revocation, phone/email login");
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
        // Unknown schema must still fail closed, even for an otherwise clean user.
        await using (var drift = new NpgsqlConnection(connection))
        {
            await drift.OpenAsync();
            async Task Execute(string statement)
            {
                await using var cmd = new NpgsqlCommand(statement,drift);
                await cmd.ExecuteNonQueryAsync();
            }
            await Execute("""ALTER TABLE public."CourseClasses" ADD COLUMN "SyntheticUnknownColumn" integer""");
            try
            {
                var denied = await HardDelete(other,true);
                Require(denied.StatusCode==503,$"unknown schema fails closed (actual {denied.StatusCode})");
            }
            finally
            {
                await Execute("""ALTER TABLE public."CourseClasses" DROP COLUMN "SyntheticUnknownColumn" """);
            }
        }
        Console.WriteLine("PG_HARD_DELETE_UNKNOWN_SCHEMA_REJECTED");
        // The archive stores historical JSON actor IDs; an empty reviewed table is safe,
        // but populated archive data has no approved hard-delete dependency policy yet.
        await using (var archive = new NpgsqlConnection(connection))
        {
            await archive.OpenAsync();
            async Task Execute(string statement)
            {
                await using var cmd = new NpgsqlCommand(statement, archive);
                await cmd.ExecuteNonQueryAsync();
            }
            await Execute("""
                INSERT INTO public."LegacyCourseCutoverArchive" ("SourceKind","SourceId","ReviewFingerprint","Payload")
                VALUES ('SyntheticIdentityGuard',1,repeat('a',64),'{}'::jsonb)
                """);
            try
            {
                var denied = await HardDelete(other,true);
                Require(denied.StatusCode==503,$"populated archive fails closed (actual {denied.StatusCode})");
            }
            finally
            {
                await Execute("""
                    DELETE FROM public."LegacyCourseCutoverArchive" WHERE "SourceKind"='SyntheticIdentityGuard' AND "SourceId"=1
                    """);
            }
        }
        Console.WriteLine("PG_HARD_DELETE_POPULATED_ARCHIVE_REJECTED");
        var protectedResult = await HardDelete(target,true);
        Require(protectedResult.StatusCode==409,$"protected audit actor (actual {protectedResult.StatusCode})");
        var cleanResult = await HardDelete(other,true);
        Require(cleanResult.IsSuccess,$"permanent delete without dependencies (actual {cleanResult.StatusCode})");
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
