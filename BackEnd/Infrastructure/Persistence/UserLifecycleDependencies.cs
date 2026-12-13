using Microsoft.EntityFrameworkCore;

namespace LanguageInstitute.Infrastructure.Persistence;

internal enum HardDeleteDecision { Clear, Protected, Unavailable }

/// <summary>Conservative, opt-in guard for reviewed PostgreSQL schema under an approved maintenance fence.
/// Never silently cascade protected history; unknown schema fails closed.</summary>
internal sealed class UserLifecycleDependencies(AppDbContext db, UserLifecycleSql store)
{
    private static readonly HashSet<string> BaselineFks=new(StringComparer.Ordinal)
    {
        "Articles|AuthorId|r",
        "AssignmentSubmissions|GradedByUserId|r",
        "AssignmentSubmissions|StudentUserId|r",
        "AttendanceRecords|StudentUserId|r",
        "AuditLogs|ActorUserId|r",
        "Certificates|IssuedByUserId|r",
        "ChatMessages|UserId|r",
        "ClassAnnouncements|AuthorUserId|r",
        "ClassAssignments|CreatedByTeacherUserId|r",
        "ClassEnrollments|StudentUserId|r",
        "ClassQuizzes|CreatedByTeacherUserId|r",
        "CourseClasses|TeacherUserId|n",
        "EmailNotificationLogs|UserId|c",
        "InAppNotifications|UserId|c",
        "Invoices|StudentUserId|r",
        "LibraryItems|UploadedByUserId|r",
        "LiveSessionParticipants|UserId|r",
        "LiveSessions|TeacherUserId|r",
        "ModuleItemCompletions|UserId|c",
        "NotificationBroadcasts|AuthorUserId|r",
        "NotificationPreferences|UserId|c",
        "PaymentRecords|ReceivedByUserId|r",
        "PlacementAttempts|UserId|r",
        "QuestionBankItems|CreatedByUserId|r",
        "QuizAttempts|StudentUserId|r",
        "RefreshTokens|UserId|c",
        "Reviews|AuthorUserId|r",
        "Reviews|TeacherUserId|r",
        "SessionFeedbacks|UserId|r",
        "StudentGrammarLessons|UserId|c",
        "StudentWords|UserId|c",
        "SurveySubmissions|StudentId|r",
        "TeacherProfiles|UserId|r",
        "WaitlistEntries|StudentUserId|r",
        "WebPushSubscriptions|UserId|c",
    };
    private static string Quote(string s) => "\""+s.Replace("\"","\"\"")+"\"";
    private static string Table(string name) => "public."+Quote(name);
    private static bool ActorColumn(string name) => name is "CreatedBy" or "UpdatedBy" or "DeletedBy"
        || name.EndsWith("UserId",StringComparison.Ordinal) || name is "AuthorId" or "StudentId" or "ActorId" or "TargetId" or "RelatedEntityId";

    public async Task<HardDeleteDecision> CheckAsync(int target,CancellationToken ct)
    {
        if(!store.IsPostgres) return HardDeleteDecision.Unavailable;
        var expected=db.Model.GetRelationalModel().Tables.ToDictionary(t=>t.Name,
            t=>t.Columns.Select(c=>c.Name).ToHashSet(StringComparer.Ordinal),StringComparer.Ordinal);
        expected["__EFMigrationsHistory"]=new(StringComparer.Ordinal) {"MigrationId","ProductVersion"};
        // PC05B archive is SQL-owned, not an EF entity. Require its exact reviewed columns
        // whenever the matching grammar Program column is in the current EF model.
        const string archive = "LegacyCourseCutoverArchive";
        bool archiveExpected = expected.TryGetValue("GrammarLessons", out var grammarColumns)
            && grammarColumns.Contains("RelatedProgramId");
        if (archiveExpected)
            expected[archive]=new(StringComparer.Ordinal) {"SourceKind","SourceId","ReviewFingerprint","Payload","CapturedAt"};
        bool staged;
        await using(var probe=store.Command("""
            SELECT to_regclass('public."IdentityChangeRequests"') IS NOT NULL OR to_regclass('public."VerifiedUserPhones"') IS NOT NULL
            """))
            staged=await probe.ExecuteScalarAsync(ct) is true;
        if(staged)
        {
            expected["IdentityChangeRequests"]=new(StringComparer.Ordinal){"Id","TargetId","ActorId","Kind","Value","OldDigest","NewDigest","BaselineDigest","ExpiresAt","Attempts","Delivered"};
            expected["VerifiedUserPhones"]=new(StringComparer.Ordinal){"UserId","Phone","VerifiedAt"};
        }
        // Freeze writes to all known tables before dependency reads; Users already locked by write scope.
        // A missing relation or lock timeout aborts the transaction. DDL outside this set must be fenced operationally.
        var tables=expected.Keys.Where(t=>t!="Users").OrderBy(t=>t,StringComparer.Ordinal).ToArray();
        if(tables.Length>0) await store.ExecuteAsync("LOCK TABLE "+string.Join(",",tables.Select(Table))+" IN SHARE ROW EXCLUSIVE MODE",ct);
        var columns=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);
        var integerColumns=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);
        await using(var cmd=store.Command("""
            SELECT c.relname,a.attname,a.atttypid IN ('int4'::regtype,'int8'::regtype,'int2'::regtype),
                c.relkind='r' AND NOT c.relrowsecurity AND NOT c.relforcerowsecurity
            FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
            JOIN pg_catalog.pg_attribute a ON a.attrelid=c.oid AND a.attnum>0 AND NOT a.attisdropped
            WHERE n.nspname='public' AND c.relkind IN ('r','p','f') ORDER BY c.relname,a.attnum
            """))
        await using(var r=await cmd.ExecuteReaderAsync(ct))
        {
            while(await r.ReadAsync(ct))
            {
                if(!r.GetBoolean(3)) return HardDeleteDecision.Unavailable;
                string table=r.GetString(0),column=r.GetString(1);
                if(!columns.TryGetValue(table,out var set)) columns[table]=set=new(StringComparer.Ordinal);
                set.Add(column);
                if(!integerColumns.TryGetValue(table,out var ints)) integerColumns[table]=ints=new(StringComparer.Ordinal);
                if(r.GetBoolean(2)) ints.Add(column);
            }
        }
        if(columns.Count!=expected.Count || expected.Any(t=>!columns.TryGetValue(t.Key,out var set)||!set.SetEquals(t.Value)))
            return HardDeleteDecision.Unavailable;
        // Archived JSON can contain historical actor IDs that cannot be covered by the
        // relational column scan. Until its semantic dependency policy is reviewed at
        // cutover, a populated archive blocks hard deletion for every account.
        if (archiveExpected)
        {
            await using var archiveProbe = store.Command("""
                SELECT EXISTS (SELECT 1 FROM public."LegacyCourseCutoverArchive")
                """);
            if (await archiveProbe.ExecuteScalarAsync(ct) is true)
                return HardDeleteDecision.Unavailable;
        }
        await using(var cmd=store.Command("""
            SELECT EXISTS (
              SELECT 1 FROM pg_catalog.pg_trigger g JOIN pg_catalog.pg_class c ON c.oid=g.tgrelid
              JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND NOT g.tgisinternal
            ) OR EXISTS (
              SELECT 1 FROM pg_catalog.pg_rewrite w JOIN pg_catalog.pg_class c ON c.oid=w.ev_class
              JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relkind='r'
            )
            """))
            if(await cmd.ExecuteScalarAsync(ct) is true) return HardDeleteDecision.Unavailable;
        var fks=new HashSet<string>(StringComparer.Ordinal);
        var fkColumns=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);
        await using(var cmd=store.Command("""
            SELECT n.nspname,t.relname,a.attname,c.confdeltype::text,
                c.convalidated AND cardinality(c.conkey)=1 AND cardinality(c.confkey)=1
                  AND c.confkey[1]=(SELECT attnum FROM pg_catalog.pg_attribute WHERE attrelid=c.confrelid AND attname='Id')
            FROM pg_catalog.pg_constraint c JOIN pg_catalog.pg_class t ON t.oid=c.conrelid
            JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
            LEFT JOIN pg_catalog.pg_attribute a ON a.attrelid=t.oid AND a.attnum=c.conkey[1]
            WHERE c.contype='f' AND c.confrelid='public."Users"'::regclass
            """))
        await using(var r=await cmd.ExecuteReaderAsync(ct))
        {
            while(await r.ReadAsync(ct))
            {
                if(r.GetString(0)!="public" || r.IsDBNull(2) || !r.GetBoolean(4)) return HardDeleteDecision.Unavailable;
                string table=r.GetString(1),column=r.GetString(2);
                if(!fks.Add(table+"|"+column+"|"+r.GetString(3))) return HardDeleteDecision.Unavailable;
                if(!fkColumns.TryGetValue(table,out var set)) fkColumns[table]=set=new(StringComparer.Ordinal);
                set.Add(column);
            }
        }
        var expectedFks=new HashSet<string>(BaselineFks,StringComparer.Ordinal);
        if(staged) expectedFks.UnionWith(new[]{"IdentityChangeRequests|TargetId|r","IdentityChangeRequests|ActorId|r","VerifiedUserPhones|UserId|r"});
        if(!expectedFks.SetEquals(fks)) return HardDeleteDecision.Unavailable;
        foreach(var table in columns.Keys.OrderBy(t=>t,StringComparer.Ordinal))
        {
            // Preserve audit target IDs as history; actor references remain protected.
            // Polymorphic RelatedEntityId/TargetId are checked conservatively.
            var checks=columns[table].Where(ActorColumn).ToHashSet(StringComparer.Ordinal);
            if(fkColumns.TryGetValue(table,out var direct)) checks.UnionWith(direct);
            if(checks.Any(c=>!integerColumns[table].Contains(c))) return HardDeleteDecision.Unavailable;
            if(checks.Count==0) continue;
            var condition="("+string.Join(" OR ",checks.OrderBy(c=>c,StringComparer.Ordinal).Select(c=>Quote(c)+"=@target"))+")";
            if(table=="Users") condition+=" AND \"Id\"<>@target";
            // Only own refresh rows and own verified binding are cleanup candidates.
            if(table is "RefreshTokens" or "VerifiedUserPhones") condition+=" AND \"UserId\"<>@target";
            await using var cmd=store.Command("SELECT EXISTS (SELECT 1 FROM "+Table(table)+" WHERE "+condition+")",("target",target));
            if(await cmd.ExecuteScalarAsync(ct) is true) return HardDeleteDecision.Protected;
        }
        return HardDeleteDecision.Clear;
    }
}
