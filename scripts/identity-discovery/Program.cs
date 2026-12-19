using LanguageInstitute.Application;
using LanguageInstitute.Infrastructure;
using LanguageInstitute.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

if (args.SequenceEqual(new[]{"--operator-audit"})) { await OperatorAudit.RunOperatorAsync(); return; }
if (!int.TryParse(Environment.GetEnvironmentVariable("TOBE_FIXTURE_PG_PORT"),out var port) || port is <1 or >65535)
    throw new InvalidOperationException("Missing isolated fixture port.");
var password=Environment.GetEnvironmentVariable("TOBE_FIXTURE_PG_PASSWORD");
if(password?.Length != 48 || !password.All(Uri.IsHexDigit)) throw new InvalidOperationException("Missing generated fixture password.");
var connection=new NpgsqlConnectionStringBuilder {Host="127.0.0.1",Port=port,Database="tobe_identity_fixture",Username="postgres",Password=password,Pooling=false}.ConnectionString;
var builder=Host.CreateApplicationBuilder(new HostApplicationBuilderSettings{EnvironmentName=Environments.Staging,Args=[]});
builder.Configuration["ConnectionStrings:DefaultConnection"]=connection;
builder.Services.AddApplication(); builder.Services.AddInfrastructure(builder.Configuration);
using var host=builder.Build();
await using(var scope=host.Services.CreateAsyncScope()) {
    var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    if(db.Database.HasPendingModelChanges()) throw new InvalidOperationException("Baseline model drift.");
}
await DatabaseInitializer.InitializeAsync(host.Services);
var mode=args.SingleOrDefault() ?? "--fresh-final-startup";
switch(mode) {
 case "--fresh-final-startup": Console.WriteLine("COURSE_CLASS_BASELINE_STARTUP_COMPLETE"); break;
 case "--canonical-fixture": CanonicalFixture.CheckContract(); await CanonicalFixture.CheckDatabaseAsync(connection); break;
 case "--authorization-fixture": await AuthorizationFixture.RunAsync(connection); break;
 case "--identity-change-fixture": await IdentityChangeFixture.RunAsync(connection); break;
 case "--class-planning-fixture":
   await using(var scope=host.Services.CreateAsyncScope()) {
     var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
     await ClassPlanningFixture.RunAsync(connection,(await db.Database.GetAppliedMigrationsAsync()).Last());
   }
   break;
 default: throw new InvalidOperationException("Unknown fixture mode.");
}