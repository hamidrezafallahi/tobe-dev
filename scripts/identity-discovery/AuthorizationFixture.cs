using Common;
using LanguageInstitute.Application.Common.Interfaces;
using LanguageInstitute.Application.Features.Users;
using LanguageInstitute.Domain.Entities;
using LanguageInstitute.Domain.Interfaces;
using LanguageInstitute.Infrastructure.Persistence;
using LanguageInstitute.Infrastructure.Repository;
using LanguageInstitute.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

internal static class AuthorizationFixture
{
    private static void Require(bool condition,string name)
    {
        if(!condition) throw new InvalidOperationException("Authorization fixture failed: "+name);
    }

    // Only instrumentation is a pause AFTER the actual production lock is acquired.
    private sealed class PausedScope(IUserManagementWriteScope actual) : IUserManagementWriteScope
    {
        public TaskCompletionSource Acquired { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<IUserManagementTransaction> BeginAsync(CancellationToken ct)
        {
            var tx=await actual.BeginAsync(ct);
            Acquired.TrySetResult();
            try { await Release.Task.WaitAsync(TimeSpan.FromSeconds(10),ct); return tx; }
            catch { await tx.DisposeAsync(); throw; }
        }
    }

    private static Task<ServiceResponse> Update(IServiceProvider services, IUserManagementWriteScope writes,
        int? actor, int target, string? role=null, bool? active=null, string? name=null, string? phone=null,
        CancellationToken ct=default)
        => AsResponse(new UpdateUserCommandHandler(services.GetRequiredService<IUnitOfWork>(),
            services.GetRequiredService<IPasswordHasherService>(),services.GetRequiredService<IAuditLogWriter>(),writes)
            .Handle(new UpdateUserCommand(target,name,null,phone,role,active,null,actor),ct));

    private static Task<ServiceResponse> Delete(IServiceProvider services,IUserManagementWriteScope writes,int? actor,int target,CancellationToken ct)
        => AsResponse(new DeleteUserCommandHandler(services.GetRequiredService<IUnitOfWork>(),writes)
            .Handle(new DeleteUserCommand(target,actor),ct));

    private static Task<ServiceResponse> Create(IServiceProvider services,IUserManagementWriteScope writes,int? actor,CancellationToken ct)
        => AsResponse(new CreateUserCommandHandler(services.GetRequiredService<IUnitOfWork>(),
            services.GetRequiredService<IPasswordHasherService>(),writes)
            .Handle(new CreateUserCommand("denied-fixture@example.invalid","Fixture#12345","Denied","Fixture","Student","+12025550123",actor,true,"fixture.denied"),ct));
    private static async Task<ServiceResponse> AsResponse<T>(Task<T> task) where T:ServiceResponse => await task;

    private static async Task<(ServiceResponse First,ServiceResponse Second)> Race(
        ServiceProvider root,string connection,
        Func<IServiceProvider,IUserManagementWriteScope,CancellationToken,Task<ServiceResponse>> first,
        Func<IServiceProvider,IUserManagementWriteScope,CancellationToken,Task<ServiceResponse>> second)
    {
        using var cts=new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var ct=cts.Token;
        await using var a=root.CreateAsyncScope();
        await using var b=root.CreateAsyncScope();
        var dbA=a.ServiceProvider.GetRequiredService<AppDbContext>();
        var dbB=b.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbA.Database.OpenConnectionAsync(ct); await dbB.Database.OpenConnectionAsync(ct);
        var pidA=((NpgsqlConnection)dbA.Database.GetDbConnection()).ProcessID;
        var pidB=((NpgsqlConnection)dbB.Database.GetDbConnection()).ProcessID;
        Require(pidA!=pidB,"independent backends");
        await using var observer=new NpgsqlConnection(connection); await observer.OpenAsync(ct);
        var paused=new PausedScope(a.ServiceProvider.GetRequiredService<IUserManagementWriteScope>());
        var firstTask=first(a.ServiceProvider,paused,ct);
        Task<ServiceResponse>? secondTask=null;
        bool blocked=false;
        try
        {
            var initial=await Task.WhenAny(firstTask,paused.Acquired.Task).WaitAsync(TimeSpan.FromSeconds(5),ct);
            if(initial==firstTask) { await firstTask; throw new InvalidOperationException("first handler completed before lock pause"); }
            secondTask=second(b.ServiceProvider,b.ServiceProvider.GetRequiredService<IUserManagementWriteScope>(),ct);
            // 2 seconds is below the actual 5-second lock_timeout; release immediately after evidence.
            var deadline=System.Diagnostics.Stopwatch.StartNew();
            while(deadline.Elapsed<TimeSpan.FromSeconds(2) && !secondTask.IsCompleted)
            {
                await using var check=new NpgsqlCommand("SELECT @first = ANY(pg_blocking_pids(@second))",observer);
                check.Parameters.AddWithValue("first",pidA); check.Parameters.AddWithValue("second",pidB);
                if(await check.ExecuteScalarAsync(ct) is true) { blocked=true; break; }
                await Task.Delay(25,ct);
            }
        }
        finally
        {
            paused.Release.TrySetResult();
            // Always drain both operations before disposing scopes, even on failed instrumentation.
            if(secondTask is null) await firstTask;
            else await Task.WhenAll(firstTask,secondTask);
        }
        Require(blocked && secondTask is not null,"actual management lock contention observed");
        return (await firstTask,await secondTask!);
    }

    public static async Task RunAsync(string connection)
    {
        var builder=new NpgsqlConnectionStringBuilder(connection);
        Require(builder.Host=="127.0.0.1" && builder.Database=="tobe_identity_fixture" && builder.Username=="postgres","fixed fixture target");
        await using(var guard=new NpgsqlConnection(connection))
        {
            await guard.OpenAsync();
            await using var check=new NpgsqlCommand("""
                SELECT current_database()='tobe_identity_fixture'
                  AND current_user='postgres'
                  AND (SELECT count(*) FROM public."__EFMigrationsHistory")=1
                  AND (SELECT count(*) FROM public."Users")=5
                  AND EXISTS (SELECT 1 FROM public."Roles" WHERE "Name" IN ('Director','Developer','Staff','Teacher'))
                """,guard);
            Require(await check.ExecuteScalarAsync() is true,"restored baseline guard");
        }
        // Real repository/UoW, EF provider, authorization handlers, transaction service and audit.
        var services=new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        services.AddDbContext<AppDbContext>(o=>o.UseNpgsql(connection));
        services.AddScoped<IUnitOfWork,UnitOfWork>();
        services.AddScoped<IUserRepository,UserRepository>();
        services.AddScoped<IRefreshTokenRepository,RefreshTokenRepository>();
        services.AddScoped<IRoleRepository,RoleRepository>();
        services.AddScoped<IAuditLogRepository,AuditLogRepository>();
        services.AddScoped<IUserManagementWriteScope,UserManagementWriteScope>();
        services.AddScoped<IPasswordHasherService,PasswordHasherService>();
        services.AddScoped<IAuditLogWriter,AuditLogWriter>();
        await using var root=services.BuildServiceProvider(validateScopes:true);
        int developer,staff,student,guest,firstDirector,secondDirector,teacher;
        int directorRole,staffRole,developerRole,teacherRole,studentRole;
        await using(var scope=root.CreateAsyncScope())
        {
            var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var roleNames = new[]{"Director","Developer","Staff","Teacher"};
            var allRoles = await db.Set<Role>().ToListAsync();
            var roles = roleNames.Select(name => allRoles.Single(r => r.Name == name)).ToArray();
            foreach(var seededDirector in await db.Set<User>().Where(u=>u.Role.Name=="Director").ToListAsync())
                seededDirector.SetActive(false);
            await db.SaveChangesAsync();
            directorRole=roles[0].Id; developerRole=roles[1].Id; staffRole=roles[2].Id; teacherRole=roles[3].Id;
            studentRole=await db.Set<Role>().Where(r=>r.Name=="Student").Select(r=>r.Id).SingleAsync();
            int guestRole=await db.Set<Role>().Where(r=>r.Name=="Guest").Select(r=>r.Id).SingleAsync();
            var users=new[]{User.Create("pg-dev@example.invalid","fixture","Developer","Fixture",developerRole,"+12025550123"),
                User.Create("pg-staff@example.invalid","fixture","Staff","Fixture",staffRole,"+12025550123"),
                User.Create("pg-student@example.invalid","fixture","Student","Fixture",studentRole,"+12025550123"),
                User.Create("pg-guest@guest.invalid","fixture","Guest","Fixture",guestRole,"+12025550123"),
                User.Create("pg-director-a@example.invalid","fixture","Director A","Fixture",directorRole,"+12025550123"),
                User.Create("pg-director-b@example.invalid","fixture","Director B","Fixture",directorRole,"+12025550123"),
                User.Create("pg-teacher@example.invalid","fixture","Teacher","Fixture",teacherRole,"+12025550123")};
            db.Set<User>().AddRange(users); await db.SaveChangesAsync();
            (developer,staff,student,guest,firstDirector,secondDirector,teacher)=(users[0].Id,users[1].Id,users[2].Id,users[3].Id,users[4].Id,users[5].Id,users[6].Id);
        }

        async Task<ServiceResponse> Run(Func<IServiceProvider,IUserManagementWriteScope,CancellationToken,Task<ServiceResponse>> action)
        {
            await using var scope=root.CreateAsyncScope();
            return await action(scope.ServiceProvider,scope.ServiceProvider.GetRequiredService<IUserManagementWriteScope>(),CancellationToken.None);
        }
        async Task<int> DirectorCount()
        {
            await using var scope=root.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Set<User>()
                .CountAsync(u=>u.RoleId==directorRole && u.IsActive && !u.IsDeleted);
        }
        async Task CheckState(int id,bool active,bool deleted,int roleId,string name)
        {
            await using var scope=root.CreateAsyncScope();
            var row=await scope.ServiceProvider.GetRequiredService<AppDbContext>().Set<User>().IgnoreQueryFilters().SingleAsync(u=>u.Id==id);
            Require(row.IsActive==active && row.IsDeleted==deleted && row.RoleId==roleId && row.FirstName==name && row.LastName=="Fixture","persisted state");
        }
        Require((await Run((s,w,c)=>Update(s,w,null,student,name:"Denied",ct:c))).StatusCode==403,"missing actor");
        Require((await Run((s,w,c)=>Update(s,w,int.MaxValue,student,name:"Denied",ct:c))).StatusCode==403,"unknown actor");
        Require((await Run((s,w,c)=>Update(s,w,staff,firstDirector,role:"Student",name:"Denied",ct:c))).StatusCode==403,"staff target");
        Require((await Run((s,w,c)=>Update(s,w,staff,student,role:"Director",name:"Denied",ct:c))).StatusCode==403,"staff proposed role");
        Require((await Run((s,w,c)=>Update(s,w,firstDirector,developer,name:"Denied",ct:c))).StatusCode==403,"developer target");
        Require((await Run((s,w,c)=>Update(s,w,developer,guest,name:"Denied",ct:c))).StatusCode==403,"guest target");
        Require((await Run((s,w,c)=>Update(s,w,staff,teacher,phone:"invalid",name:"Denied",ct:c))).StatusCode==400,"invalid phone change");
        Require((await Run((s,w,c)=>Delete(s,w,firstDirector,firstDirector,c))).StatusCode==403,"self delete");
        await CheckState(student,true,false,studentRole,"Student"); await CheckState(teacher,true,false,teacherRole,"Teacher");
        Require((await Run((s,w,c)=>Update(s,w,staff,student,name:"Allowed",ct:c))).IsSuccess,"staff legitimate edit");
        await CheckState(student,true,false,studentRole,"Allowed");
        Console.WriteLine("PG_AUTHORIZATION_MATRIX_COMPLETE");

        // Two separate handlers contend; winner deactivates A, loser tries to delete B.
        Require(await DirectorCount()==2,"two active directors");
        var race=await Race(root,connection,(s,w,c)=>Update(s,w,developer,firstDirector,active:false,ct:c),
            (s,w,c)=>Delete(s,w,developer,secondDirector,c));
        Require(race.First.IsSuccess && race.Second.StatusCode==409 &&
            race.Second.Error=="At least one active Director is required.","deactivate/delete race");
        Require(await DirectorCount()==1,"director survives");
        await CheckState(firstDirector,false,false,directorRole,"Director A");
        await CheckState(secondDirector,true,false,directorRole,"Director B");
        Console.WriteLine("PG_LAST_DIRECTOR_RACE_COMPLETE: deactivate/delete; one success, one invariant 409");

        // Reactivate only the known synthetic account using the real authorized path.
        Require((await Run((s,w,c)=>Update(s,w,developer,firstDirector,active:true,ct:c))).IsSuccess,"reactivate fixture");
        var secondRace=await Race(root,connection,(s,w,c)=>Update(s,w,developer,firstDirector,role:"Student",ct:c),
            (s,w,c)=>Update(s,w,developer,secondDirector,active:false,ct:c));
        Require(secondRace.First.IsSuccess && secondRace.Second.StatusCode==409 &&
            secondRace.Second.Error=="At least one active Director is required.","demote/deactivate race");
        Require(await DirectorCount()==1,"director survives demotion");
        await CheckState(firstDirector,true,false,studentRole,"Director A");
        await CheckState(secondDirector,true,false,directorRole,"Director B");
        Console.WriteLine("PG_LAST_DIRECTOR_RACE_COMPLETE: demote/deactivate; one success, one invariant 409");

        // The second actor enters while active but waits for the first handler to revoke its management access.
        var stale=await Race(root,connection,(s,w,c)=>Update(s,w,developer,staff,active:false,ct:c),
            (s,w,c)=>Update(s,w,staff,student,name:"Denied after wait",ct:c));
        Require(stale.First.IsSuccess && stale.Second.StatusCode==403,"actor rechecked after lock");
        await CheckState(student,true,false,studentRole,"Allowed");
        Require((await Run((s,w,c)=>Create(s,w,staff,c))).StatusCode==403,"inactive create denied");
        Require((await Run((s,w,c)=>Delete(s,w,staff,student,c))).StatusCode==403,"inactive delete denied");
        Require((await Run((s,w,c)=>Update(s,w,developer,staff,active:true,ct:c))).IsSuccess,"reactivate staff");
        Require((await Run((s,w,c)=>Update(s,w,developer,staff,role:"Student",ct:c))).IsSuccess,"demote staff");
        Require((await Run((s,w,c)=>Update(s,w,staff,student,name:"Denied",ct:c))).StatusCode==403,"demoted actor denied");
        Require((await Run((s,w,c)=>Delete(s,w,developer,staff,c))).IsSuccess,"delete fixture actor");
        Require((await Run((s,w,c)=>Update(s,w,staff,student,name:"Denied",ct:c))).StatusCode==403,"deleted actor denied");
        await CheckState(student,true,false,studentRole,"Allowed");
        Require(await DirectorCount()==1,"final director count");
        Console.WriteLine("PG_STALE_ACTOR_RACE_COMPLETE: blocked request rechecks committed actor state");
        Console.WriteLine("T03.1_POSTGRES_AUTHORIZATION_COMPLETE");
    }
}
