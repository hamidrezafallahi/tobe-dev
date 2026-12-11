-- T02.1 discovery only. PostgreSQL + psql. Run on authorized ISOLATED copy only.
-- Requires explicit -v target_schema=... -v expected_database=... and a least-privilege read-only login.
-- Use psql -X -f (noninteractive). Verify isolated target independently; a name is not proof of isolation.
-- No canonical phone proof: SQL checks raw values and shape only. No raw PII output.
\set ON_ERROR_STOP on
\set ON_ERROR_ROLLBACK off
\if :{?target_schema}
\else
  \echo 'ERROR: missing target_schema'
  SELECT 1/0;
\endif
\if :{?expected_database}
\else
  \echo 'ERROR: missing expected_database'
  SELECT 1/0;
\endif
BEGIN TRANSACTION ISOLATION LEVEL REPEATABLE READ READ ONLY;
SET LOCAL statement_timeout = '30s';
SET LOCAL lock_timeout = '5s';
SET LOCAL idle_in_transaction_session_timeout = '60s';
SET LOCAL TIME ZONE 'UTC';
SET LOCAL search_path = pg_catalog;
-- Guard BEFORE reading account rows. Reject RLS even when the caller can bypass it.
-- Reject table/view substitution, privileged roles and write privileges on audit tables.
SELECT (current_database() = :'expected_database'
        AND current_setting('transaction_read_only') = 'on'
        AND NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname=current_user AND (rolsuper OR rolbypassrls))
        AND (SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
             WHERE n.nspname=:'target_schema' AND c.relname IN ('Users','__EFMigrationsHistory')
               AND c.relkind='r' AND NOT c.relrowsecurity AND NOT c.relforcerowsecurity
               AND NOT has_table_privilege(c.oid,'INSERT,UPDATE,DELETE,TRUNCATE,TRIGGER')
               AND NOT has_any_column_privilege(c.oid,'INSERT,UPDATE'))=2
        AND (SELECT count(*) FROM pg_attribute a JOIN pg_class c ON c.oid=a.attrelid
             JOIN pg_namespace n ON n.oid=c.relnamespace
             WHERE n.nspname=:'target_schema' AND c.relname='Users' AND a.attnum>0
               AND NOT a.attisdropped AND a.attnotnull AND a.atttypid='boolean'::regtype
               AND a.attname IN ('IsActive','IsDeleted'))=2) AS audit_target_ok
\gset
\if :audit_target_ok
\else
  \echo 'ERROR: database/schema, role privileges, RLS or account state columns failed audit guard'
  SELECT 1/0;
\endif
SELECT transaction_timestamp() AS report_utc,
       current_setting('server_version') AS server_version,
       current_setting('transaction_read_only') AS read_only,
       current_setting('transaction_isolation') AS isolation;

-- Fail closed on missing tables or privileges; no DDL/repair.
SELECT "MigrationId", "ProductVersion"
FROM :"target_schema"."__EFMigrationsHistory" ORDER BY "MigrationId";

SELECT a.attname AS column_name, format_type(a.atttypid,a.atttypmod) AS data_type,
       a.attnotnull AS not_null, a.attidentity AS identity_kind, co.collname AS collation
FROM pg_attribute a JOIN pg_class t ON t.oid=a.attrelid
JOIN pg_namespace n ON n.oid=t.relnamespace
LEFT JOIN pg_collation co ON co.oid=a.attcollation
WHERE n.nspname=:'target_schema' AND t.relname='Users'
  AND a.attnum>0 AND NOT a.attisdropped
  AND a.attname IN ('Id','Email','Phone','IsDeleted','IsActive','RoleId','MustChangePassword')
ORDER BY a.attnum;

SELECT ix.relname AS index_name, i.indisunique AS is_unique,
       i.indisvalid AS is_valid, i.indisready AS is_ready,
       pg_get_expr(i.indpred,i.indrelid) AS predicate,
       pg_get_indexdef(i.indexrelid) AS definition
FROM pg_index i JOIN pg_class t ON t.oid=i.indrelid
JOIN pg_class ix ON ix.oid=i.indexrelid JOIN pg_namespace n ON n.oid=t.relnamespace
WHERE n.nspname=:'target_schema' AND t.relname='Users'
ORDER BY ix.relname;

SELECT srcn.nspname AS source_schema, src.relname AS source_table,
       con.conname AS constraint_name, con.convalidated AS validated,
       CASE con.confdeltype WHEN 'a' THEN 'NO ACTION' WHEN 'r' THEN 'RESTRICT'
         WHEN 'c' THEN 'CASCADE' WHEN 'n' THEN 'SET NULL' WHEN 'd' THEN 'SET DEFAULT'
         ELSE 'UNKNOWN' END AS delete_action,
       pg_get_constraintdef(con.oid) AS definition
FROM pg_constraint con JOIN pg_class src ON src.oid=con.conrelid
JOIN pg_namespace srcn ON srcn.oid=src.relnamespace
JOIN pg_class dst ON dst.oid=con.confrelid JOIN pg_namespace dstn ON dstn.oid=dst.relnamespace
WHERE con.contype='f' AND dstn.nspname=:'target_schema' AND dst.relname='Users'
ORDER BY source_schema,source_table,constraint_name;

-- Mutually exclusive account states; deleted wins over active flag.
WITH u AS (
 SELECT CASE WHEN "IsDeleted" THEN 'deleted' WHEN "IsActive" THEN 'active' ELSE 'inactive' END AS state,
        "IsDeleted", "IsActive", "Email", "Phone"
 FROM :"target_schema"."Users"
), states(state) AS (VALUES ('active'),('inactive'),('deleted'))
SELECT s.state, count(u.state) AS total,
 count(*) FILTER (WHERE u.state IS NOT NULL AND u."IsDeleted" AND u."IsActive") AS deleted_active_flag,
 count(*) FILTER (WHERE u.state IS NOT NULL AND (u."Email" IS NULL OR btrim(u."Email")='')) AS email_missing_space_trim,
 count(*) FILTER (WHERE u."Email" IS NOT NULL AND u."Email" COLLATE "C" <> lower(btrim(u."Email")) COLLATE "C") AS email_sql_normalization_candidate,
 count(*) FILTER (WHERE char_length(u."Email")>256) AS email_over_length,
 count(*) FILTER (WHERE u."Email" IS NOT NULL AND btrim(u."Email")<>'' AND btrim(u."Email") COLLATE "C" !~ '^[^@[:space:]]+@[^@[:space:]]+
 count(*) FILTER (WHERE u.state IS NOT NULL AND u."Phone" IS NULL) AS phone_null,
 count(*) FILTER (WHERE u."Phone" IS NOT NULL AND btrim(u."Phone")='') AS phone_blank_space_trim,
 count(*) FILTER (WHERE u."Phone" ~ '^[+][1-9][0-9]{1,14}) AS phone_e164_shape_only,
 count(*) FILTER (WHERE u."Phone" IS NOT NULL AND btrim(u."Phone")<>'' AND u."Phone" !~ '^\+[1-9][0-9]{1,14}$') AS phone_requires_parser_review
FROM states s LEFT JOIN u ON u.state=s.state GROUP BY s.state ORDER BY s.state;

-- Never output grouped identifier keys. Raw values use C collation (ordinal-ish, deterministic);
-- SQL lower/btrim is approximate, not the future .NET canonicalizer. No missing/blank key grouping.
WITH u AS (
 SELECT CASE WHEN "IsDeleted" THEN 'deleted' WHEN "IsActive" THEN 'active' ELSE 'inactive' END AS state,
        "Email", "Phone" FROM :"target_schema"."Users"
), keys AS (
 SELECT state,'email_raw_exact' AS kind,"Email" COLLATE "C" AS identity_key FROM u WHERE "Email" IS NOT NULL AND btrim("Email")<>''
 UNION ALL SELECT state,'email_sql_lower_trim_approx',lower(btrim("Email")) COLLATE "C" FROM u WHERE "Email" IS NOT NULL AND btrim("Email")<>''
 UNION ALL SELECT state,'phone_raw_exact',"Phone" COLLATE "C" FROM u WHERE "Phone" IS NOT NULL AND btrim("Phone")<>''
 UNION ALL SELECT state,'phone_e164_shape_exact',"Phone" COLLATE "C" FROM u WHERE "Phone" ~ '^\+[1-9][0-9]{1,14}$'
), duplicates AS (
 SELECT kind,identity_key,count(*) AS n,count(DISTINCT state) AS states,
        bool_or(state='deleted') AS has_deleted,bool_or(state='inactive') AS has_inactive
 FROM keys GROUP BY kind,identity_key HAVING count(*)>1
), kinds(kind) AS (VALUES ('email_raw_exact'),('email_sql_lower_trim_approx'),('phone_raw_exact'),('phone_e164_shape_exact'))
SELECT k.kind,count(d.kind) AS duplicate_groups,coalesce(sum(d.n),0) AS affected_rows,
 count(*) FILTER (WHERE d.has_deleted) AS groups_with_deleted,
 count(*) FILTER (WHERE d.has_inactive) AS groups_with_inactive,
 count(*) FILTER (WHERE d.states>1) AS cross_state_groups
FROM kinds k LEFT JOIN duplicates d ON d.kind=k.kind GROUP BY k.kind ORDER BY k.kind;

ROLLBACK;
\echo 'SQL_PREFLIGHT_COMPLETE (not canonical uniqueness proof)'
) AS phone_e164_shape_only,
 count(*) FILTER (WHERE u."Phone" IS NOT NULL AND btrim(u."Phone")<>'' AND u."Phone" !~ '^[+][1-9][0-9]{1,14}) AS phone_requires_parser_review
FROM states s LEFT JOIN u ON u.state=s.state GROUP BY s.state ORDER BY s.state;

-- Never output grouped identifier keys. Raw values use C collation (ordinal-ish, deterministic);
-- SQL lower/btrim is approximate, not the future .NET canonicalizer. No missing/blank key grouping.
WITH u AS (
 SELECT CASE WHEN "IsDeleted" THEN 'deleted' WHEN "IsActive" THEN 'active' ELSE 'inactive' END AS state,
        "Email", "Phone" FROM :"target_schema"."Users"
), keys AS (
 SELECT state,'email_raw_exact' AS kind,"Email" COLLATE "C" AS identity_key FROM u WHERE "Email" IS NOT NULL AND btrim("Email")<>''
 UNION ALL SELECT state,'email_sql_lower_trim_approx',lower(btrim("Email")) COLLATE "C" FROM u WHERE "Email" IS NOT NULL AND btrim("Email")<>''
 UNION ALL SELECT state,'phone_raw_exact',"Phone" COLLATE "C" FROM u WHERE "Phone" IS NOT NULL AND btrim("Phone")<>''
 UNION ALL SELECT state,'phone_e164_shape_exact',"Phone" COLLATE "C" FROM u WHERE "Phone" ~ '^\+[1-9][0-9]{1,14}$'
), duplicates AS (
 SELECT kind,identity_key,count(*) AS n,count(DISTINCT state) AS states,
        bool_or(state='deleted') AS has_deleted,bool_or(state='inactive') AS has_inactive
 FROM keys GROUP BY kind,identity_key HAVING count(*)>1
), kinds(kind) AS (VALUES ('email_raw_exact'),('email_sql_lower_trim_approx'),('phone_raw_exact'),('phone_e164_shape_exact'))
SELECT k.kind,count(d.kind) AS duplicate_groups,coalesce(sum(d.n),0) AS affected_rows,
 count(*) FILTER (WHERE d.has_deleted) AS groups_with_deleted,
 count(*) FILTER (WHERE d.has_inactive) AS groups_with_inactive,
 count(*) FILTER (WHERE d.states>1) AS cross_state_groups
FROM kinds k LEFT JOIN duplicates d ON d.kind=k.kind GROUP BY k.kind ORDER BY k.kind;

ROLLBACK;
\echo 'SQL_PREFLIGHT_COMPLETE (not canonical uniqueness proof)'
) AS phone_requires_parser_review
FROM states s LEFT JOIN u ON u.state=s.state GROUP BY s.state ORDER BY s.state;

-- Never output grouped identifier keys. Raw values use C collation (ordinal-ish, deterministic);
-- SQL lower/btrim is approximate, not the future .NET canonicalizer. No missing/blank key grouping.
WITH u AS (
 SELECT CASE WHEN "IsDeleted" THEN 'deleted' WHEN "IsActive" THEN 'active' ELSE 'inactive' END AS state,
        "Email", "Phone" FROM :"target_schema"."Users"
), keys AS (
 SELECT state,'email_raw_exact' AS kind,"Email" COLLATE "C" AS identity_key FROM u WHERE "Email" IS NOT NULL AND btrim("Email")<>''
 UNION ALL SELECT state,'email_sql_lower_trim_approx',lower(btrim("Email")) COLLATE "C" FROM u WHERE "Email" IS NOT NULL AND btrim("Email")<>''
 UNION ALL SELECT state,'phone_raw_exact',"Phone" COLLATE "C" FROM u WHERE "Phone" IS NOT NULL AND btrim("Phone")<>''
 UNION ALL SELECT state,'phone_e164_shape_exact',"Phone" COLLATE "C" FROM u WHERE "Phone" ~ '^[+][1-9][0-9]{1,14}
), duplicates AS (
 SELECT kind,identity_key,count(*) AS n,count(DISTINCT state) AS states,
        bool_or(state='deleted') AS has_deleted,bool_or(state='inactive') AS has_inactive
 FROM keys GROUP BY kind,identity_key HAVING count(*)>1
), kinds(kind) AS (VALUES ('email_raw_exact'),('email_sql_lower_trim_approx'),('phone_raw_exact'),('phone_e164_shape_exact'))
SELECT k.kind,count(d.kind) AS duplicate_groups,coalesce(sum(d.n),0) AS affected_rows,
 count(*) FILTER (WHERE d.has_deleted) AS groups_with_deleted,
 count(*) FILTER (WHERE d.has_inactive) AS groups_with_inactive,
 count(*) FILTER (WHERE d.states>1) AS cross_state_groups
FROM kinds k LEFT JOIN duplicates d ON d.kind=k.kind GROUP BY k.kind ORDER BY k.kind;

ROLLBACK;
\echo 'SQL_PREFLIGHT_COMPLETE (not canonical uniqueness proof)'

), duplicates AS (
 SELECT kind,identity_key,count(*) AS n,count(DISTINCT state) AS states,
        bool_or(state='deleted') AS has_deleted,bool_or(state='inactive') AS has_inactive
 FROM keys GROUP BY kind,identity_key HAVING count(*)>1
), kinds(kind) AS (VALUES ('email_raw_exact'),('email_sql_lower_trim_approx'),('phone_raw_exact'),('phone_e164_shape_exact'))
SELECT k.kind,count(d.kind) AS duplicate_groups,coalesce(sum(d.n),0) AS affected_rows,
 count(*) FILTER (WHERE d.has_deleted) AS groups_with_deleted,
 count(*) FILTER (WHERE d.has_inactive) AS groups_with_inactive,
 count(*) FILTER (WHERE d.states>1) AS cross_state_groups
FROM kinds k LEFT JOIN duplicates d ON d.kind=k.kind GROUP BY k.kind ORDER BY k.kind;

ROLLBACK;
\echo 'SQL_PREFLIGHT_COMPLETE (not canonical uniqueness proof)'
) AS email_shape_review_only,
 count(*) FILTER (WHERE u.state IS NOT NULL AND u."Phone" IS NULL) AS phone_null,
 count(*) FILTER (WHERE u."Phone" IS NOT NULL AND btrim(u."Phone")='') AS phone_blank_space_trim,
 count(*) FILTER (WHERE u."Phone" ~ '^[+][1-9][0-9]{1,14}) AS phone_e164_shape_only,
 count(*) FILTER (WHERE u."Phone" IS NOT NULL AND btrim(u."Phone")<>'' AND u."Phone" !~ '^\+[1-9][0-9]{1,14}$') AS phone_requires_parser_review
FROM states s LEFT JOIN u ON u.state=s.state GROUP BY s.state ORDER BY s.state;

-- Never output grouped identifier keys. Raw values use C collation (ordinal-ish, deterministic);
-- SQL lower/btrim is approximate, not the future .NET canonicalizer. No missing/blank key grouping.
WITH u AS (
 SELECT CASE WHEN "IsDeleted" THEN 'deleted' WHEN "IsActive" THEN 'active' ELSE 'inactive' END AS state,
        "Email", "Phone" FROM :"target_schema"."Users"
), keys AS (
 SELECT state,'email_raw_exact' AS kind,"Email" COLLATE "C" AS identity_key FROM u WHERE "Email" IS NOT NULL AND btrim("Email")<>''
 UNION ALL SELECT state,'email_sql_lower_trim_approx',lower(btrim("Email")) COLLATE "C" FROM u WHERE "Email" IS NOT NULL AND btrim("Email")<>''
 UNION ALL SELECT state,'phone_raw_exact',"Phone" COLLATE "C" FROM u WHERE "Phone" IS NOT NULL AND btrim("Phone")<>''
 UNION ALL SELECT state,'phone_e164_shape_exact',"Phone" COLLATE "C" FROM u WHERE "Phone" ~ '^\+[1-9][0-9]{1,14}$'
), duplicates AS (
 SELECT kind,identity_key,count(*) AS n,count(DISTINCT state) AS states,
        bool_or(state='deleted') AS has_deleted,bool_or(state='inactive') AS has_inactive
 FROM keys GROUP BY kind,identity_key HAVING count(*)>1
), kinds(kind) AS (VALUES ('email_raw_exact'),('email_sql_lower_trim_approx'),('phone_raw_exact'),('phone_e164_shape_exact'))
SELECT k.kind,count(d.kind) AS duplicate_groups,coalesce(sum(d.n),0) AS affected_rows,
 count(*) FILTER (WHERE d.has_deleted) AS groups_with_deleted,
 count(*) FILTER (WHERE d.has_inactive) AS groups_with_inactive,
 count(*) FILTER (WHERE d.states>1) AS cross_state_groups
FROM kinds k LEFT JOIN duplicates d ON d.kind=k.kind GROUP BY k.kind ORDER BY k.kind;

ROLLBACK;
\echo 'SQL_PREFLIGHT_COMPLETE (not canonical uniqueness proof)'
) AS phone_e164_shape_only,
 count(*) FILTER (WHERE u."Phone" IS NOT NULL AND btrim(u."Phone")<>'' AND u."Phone" !~ '^[+][1-9][0-9]{1,14}) AS phone_requires_parser_review
FROM states s LEFT JOIN u ON u.state=s.state GROUP BY s.state ORDER BY s.state;

-- Never output grouped identifier keys. Raw values use C collation (ordinal-ish, deterministic);
-- SQL lower/btrim is approximate, not the future .NET canonicalizer. No missing/blank key grouping.
WITH u AS (
 SELECT CASE WHEN "IsDeleted" THEN 'deleted' WHEN "IsActive" THEN 'active' ELSE 'inactive' END AS state,
        "Email", "Phone" FROM :"target_schema"."Users"
), keys AS (
 SELECT state,'email_raw_exact' AS kind,"Email" COLLATE "C" AS identity_key FROM u WHERE "Email" IS NOT NULL AND btrim("Email")<>''
 UNION ALL SELECT state,'email_sql_lower_trim_approx',lower(btrim("Email")) COLLATE "C" FROM u WHERE "Email" IS NOT NULL AND btrim("Email")<>''
 UNION ALL SELECT state,'phone_raw_exact',"Phone" COLLATE "C" FROM u WHERE "Phone" IS NOT NULL AND btrim("Phone")<>''
 UNION ALL SELECT state,'phone_e164_shape_exact',"Phone" COLLATE "C" FROM u WHERE "Phone" ~ '^\+[1-9][0-9]{1,14}$'
), duplicates AS (
 SELECT kind,identity_key,count(*) AS n,count(DISTINCT state) AS states,
        bool_or(state='deleted') AS has_deleted,bool_or(state='inactive') AS has_inactive
 FROM keys GROUP BY kind,identity_key HAVING count(*)>1
), kinds(kind) AS (VALUES ('email_raw_exact'),('email_sql_lower_trim_approx'),('phone_raw_exact'),('phone_e164_shape_exact'))
SELECT k.kind,count(d.kind) AS duplicate_groups,coalesce(sum(d.n),0) AS affected_rows,
 count(*) FILTER (WHERE d.has_deleted) AS groups_with_deleted,
 count(*) FILTER (WHERE d.has_inactive) AS groups_with_inactive,
 count(*) FILTER (WHERE d.states>1) AS cross_state_groups
FROM kinds k LEFT JOIN duplicates d ON d.kind=k.kind GROUP BY k.kind ORDER BY k.kind;

ROLLBACK;
\echo 'SQL_PREFLIGHT_COMPLETE (not canonical uniqueness proof)'
) AS phone_requires_parser_review
FROM states s LEFT JOIN u ON u.state=s.state GROUP BY s.state ORDER BY s.state;

-- Never output grouped identifier keys. Raw values use C collation (ordinal-ish, deterministic);
-- SQL lower/btrim is approximate, not the future .NET canonicalizer. No missing/blank key grouping.
WITH u AS (
 SELECT CASE WHEN "IsDeleted" THEN 'deleted' WHEN "IsActive" THEN 'active' ELSE 'inactive' END AS state,
        "Email", "Phone" FROM :"target_schema"."Users"
), keys AS (
 SELECT state,'email_raw_exact' AS kind,"Email" COLLATE "C" AS identity_key FROM u WHERE "Email" IS NOT NULL AND btrim("Email")<>''
 UNION ALL SELECT state,'email_sql_lower_trim_approx',lower(btrim("Email")) COLLATE "C" FROM u WHERE "Email" IS NOT NULL AND btrim("Email")<>''
 UNION ALL SELECT state,'phone_raw_exact',"Phone" COLLATE "C" FROM u WHERE "Phone" IS NOT NULL AND btrim("Phone")<>''
 UNION ALL SELECT state,'phone_e164_shape_exact',"Phone" COLLATE "C" FROM u WHERE "Phone" ~ '^[+][1-9][0-9]{1,14}
), duplicates AS (
 SELECT kind,identity_key,count(*) AS n,count(DISTINCT state) AS states,
        bool_or(state='deleted') AS has_deleted,bool_or(state='inactive') AS has_inactive
 FROM keys GROUP BY kind,identity_key HAVING count(*)>1
), kinds(kind) AS (VALUES ('email_raw_exact'),('email_sql_lower_trim_approx'),('phone_raw_exact'),('phone_e164_shape_exact'))
SELECT k.kind,count(d.kind) AS duplicate_groups,coalesce(sum(d.n),0) AS affected_rows,
 count(*) FILTER (WHERE d.has_deleted) AS groups_with_deleted,
 count(*) FILTER (WHERE d.has_inactive) AS groups_with_inactive,
 count(*) FILTER (WHERE d.states>1) AS cross_state_groups
FROM kinds k LEFT JOIN duplicates d ON d.kind=k.kind GROUP BY k.kind ORDER BY k.kind;

ROLLBACK;
\echo 'SQL_PREFLIGHT_COMPLETE (not canonical uniqueness proof)'

), duplicates AS (
 SELECT kind,identity_key,count(*) AS n,count(DISTINCT state) AS states,
        bool_or(state='deleted') AS has_deleted,bool_or(state='inactive') AS has_inactive
 FROM keys GROUP BY kind,identity_key HAVING count(*)>1
), kinds(kind) AS (VALUES ('email_raw_exact'),('email_sql_lower_trim_approx'),('phone_raw_exact'),('phone_e164_shape_exact'))
SELECT k.kind,count(d.kind) AS duplicate_groups,coalesce(sum(d.n),0) AS affected_rows,
 count(*) FILTER (WHERE d.has_deleted) AS groups_with_deleted,
 count(*) FILTER (WHERE d.has_inactive) AS groups_with_inactive,
 count(*) FILTER (WHERE d.states>1) AS cross_state_groups
FROM kinds k LEFT JOIN duplicates d ON d.kind=k.kind GROUP BY k.kind ORDER BY k.kind;

ROLLBACK;
\echo 'SQL_PREFLIGHT_COMPLETE (not canonical uniqueness proof)'
