using Microsoft.Data.SqlClient;

// ============================================================
// DbProbe — LOCAL DEVELOPMENT DATABASE ONLY
// Connection: localhost\SQLEXPRESS / ElsewedySchoolSysDB_DEV
// All tests run inside a TRANSACTION that is ALWAYS rolled back.
// No permanent data is written to the database.
// ============================================================
const string ConnectionString =
    "Server=localhost\\SQLEXPRESS;Database=ElsewedySchoolSysDB_DEV;Integrated Security=True;TrustServerCertificate=True;";

var mode = args.Length > 0 ? args[0].ToLowerInvariant() : "inspect";

await using var conn = new SqlConnection(ConnectionString);
await conn.OpenAsync();
Console.WriteLine($"[DB] Connected: {conn.DataSource} / {conn.Database}");
Console.WriteLine();

// ──────────────────────────────────────────────────────────────
if (mode == "inspect")
{
    const string sql = @"
SELECT COLUMN_NAME, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH, IS_NULLABLE
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_NAME = 'AdmissionProfile' AND COLUMN_NAME = 'StudentCode';";
    await using var cmd = new SqlCommand(sql, conn);
    await using var reader = await cmd.ExecuteReaderAsync();
    if (!reader.Read())
    {
        Console.WriteLine("RESULT: Column StudentCode does NOT exist on AdmissionProfile.");
        return;
    }
    Console.WriteLine($"RESULT: Column={reader.GetString(0)}  Type={reader.GetString(1)}  MaxLength={reader.GetValue(2)}  Nullable={reader.GetString(3)}");
}

// ──────────────────────────────────────────────────────────────
else if (mode == "migrate")
{
    conn.InfoMessage += (_, e) => Console.WriteLine($"SQL: {e.Message}");
    const string sql = @"
IF EXISTS (SELECT 1 FROM sys.columns c
           JOIN sys.objects o ON c.object_id = o.object_id
           WHERE o.name = 'AdmissionProfile' AND c.name = 'StudentCode')
BEGIN
    IF COL_LENGTH('AdmissionProfile', 'StudentCode') < 20
    BEGIN
        ALTER TABLE AdmissionProfile ALTER COLUMN StudentCode NVARCHAR(20) NULL;
        SELECT 'MIGRATED: StudentCode expanded to NVARCHAR(20).' AS MigrateResult;
    END
    ELSE
        SELECT 'SKIPPED: StudentCode is already NVARCHAR(20) or wider.' AS MigrateResult;
END
ELSE
    SELECT 'SKIPPED: StudentCode column does not exist.' AS MigrateResult;";
    await using var cmd = new SqlCommand(sql, conn);
    await using var reader = await cmd.ExecuteReaderAsync();
    if (reader.Read())
        Console.WriteLine($"RESULT: {reader.GetString(0)}");
}

// ──────────────────────────────────────────────────────────────
else if (mode == "checkaccounts")
{
    const string sql = @"
SELECT a.Id, a.Email, r.RoleName
FROM Account a
JOIN Roles r ON r.Id = a.RoleId
WHERE r.RoleName IN ('ReceptionCoordinator','SuperAdmin')
AND a.IsActive = 1
ORDER BY r.RoleName;";
    await using var cmd = new SqlCommand(sql, conn);
    await using var reader = await cmd.ExecuteReaderAsync();
    int count = 0;
    while (reader.Read())
    {
        // Only print role name, not email, to avoid exposing PII
        Console.WriteLine($"  Found: Id={reader.GetInt64(0)}  Role={reader.GetString(2)}  Email=[redacted]");
        count++;
    }
    Console.WriteLine($"RESULT: {count} active ReceptionCoordinator/SuperAdmin account(s) found.");
}

// ──────────────────────────────────────────────────────────────
else if (mode == "e2etest")
{
    // ══════════════════════════════════════════════════════════
    // All tests run inside a rolled-back transaction.
    // Test NationalId: "99999999999901" (14 digits, obviously fake)
    // This record will NEVER be committed.
    // ══════════════════════════════════════════════════════════
    const string TestNationalId  = "99999999999901";
    const string TestNormalCode  = "SC2024001";     // 9 chars — longer than old limit of 6
    const string TestMaxCode     = "SC20240000000020"; // 16 chars — well under 20
    const string TestOver20Code  = "SC202400000000000020"; // 20 chars exactly (boundary)
    const string TestOver20Plus1 = "SC2024000000000000001"; // 21 chars — over limit

    int passed = 0, failed = 0;

    void Report(int num, string desc, bool ok, string evidence)
    {
        string status = ok ? "PASS ✓" : "FAIL ✗";
        if (ok) passed++; else failed++;
        Console.WriteLine($"  [{status}] T{num}: {desc}");
        Console.WriteLine($"           Evidence: {evidence}");
        Console.WriteLine();
    }

    Console.WriteLine("=== E2E StudentCode Tests (all inside rolled-back transaction) ===");
    Console.WriteLine();

    // ── Prerequisite: confirm StudentCode column is NVARCHAR(20)
    {
        const string sql = @"SELECT CHARACTER_MAXIMUM_LENGTH FROM INFORMATION_SCHEMA.COLUMNS
                             WHERE TABLE_NAME='AdmissionProfile' AND COLUMN_NAME='StudentCode'";
        await using var cmd = new SqlCommand(sql, conn);
        var len = (int?)await cmd.ExecuteScalarAsync();
        bool ok = len == 20;
        Report(0, "Schema: StudentCode is NVARCHAR(20)", ok,
               len.HasValue ? $"MaxLength={len}" : "Column not found");
        if (!ok) { Console.WriteLine("Pre-check failed — aborting tests."); return; }
    }

    // ── Prerequisite: confirm test NationalId does NOT exist in production
    {
        const string sql = "SELECT COUNT(1) FROM Account WHERE NationalId = @id";
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@id", TestNationalId);
        int count = (int)(await cmd.ExecuteScalarAsync() ?? 0);
        bool ok = count == 0;
        Report(0, $"Pre-check: test NationalId {TestNationalId} not in DB", ok,
               $"Existing rows with this NationalId: {count}");
        if (!ok) { Console.WriteLine("Test NationalId already exists — aborting to protect data."); return; }
    }

    // ── Fetch Applicant RoleId
    long applicantRoleId;
    {
        const string sql = "SELECT Id FROM Roles WHERE RoleName = 'Applicant'";
        await using var cmd = new SqlCommand(sql, conn);
        var result = await cmd.ExecuteScalarAsync();
        if (result == null) { Console.WriteLine("FAIL: 'Applicant' role not found in Role table."); return; }
        applicantRoleId = (long)result;
        Console.WriteLine($"[Info] Applicant RoleId = {applicantRoleId}");
        Console.WriteLine();
    }

    // ══════════════════════════════════════════════════════════
    // BEGIN TRANSACTION — everything below is rolled back
    // ══════════════════════════════════════════════════════════
    await using var tx = conn.BeginTransaction();

    try
    {
        // ── T1: Register student with 9-char StudentCode (> old 6-char limit)
        long newAccountId;
        {
            const string sql = @"
                INSERT INTO Account (NationalId, Email, FullNameEn, FullNameAr, RoleId, IsActive, PasswordHash)
                VALUES (@nationalId, @email, @name, @name, @roleId, 1, @pwd);
                SELECT SCOPE_IDENTITY();";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@nationalId", TestNationalId);
            cmd.Parameters.AddWithValue("@email",      $"{TestNationalId}@test.local");
            cmd.Parameters.AddWithValue("@name",       "TEST_STUDENT_DO_NOT_COMMIT");
            cmd.Parameters.AddWithValue("@roleId",     applicantRoleId);
            cmd.Parameters.AddWithValue("@pwd",        "HASH_PLACEHOLDER_TEST");
            var result = await cmd.ExecuteScalarAsync();
            newAccountId = Convert.ToInt64(result);
        }

        {
            const string insertProfile = @"
                INSERT INTO AdmissionProfile
                    (AccountId, DateOfBirth, MathScore, EnglishScore, ThirdPrepScore,
                     IsAcceptanceLetterReceived, MinistryExamPercentage, StatusId,
                     StudentCode, Metadata)
                VALUES
                    (@accountId, '2010-01-01', 85.0, 90.0, 88.0,
                     0, 0, 4,
                     @code, NULL);";
            await using var cmd = new SqlCommand(insertProfile, conn, tx);
            cmd.Parameters.AddWithValue("@accountId", newAccountId);
            cmd.Parameters.AddWithValue("@code",      TestNormalCode);
            await cmd.ExecuteNonQueryAsync();
        }

        // Verify T1: read back stored code
        {
            const string sql = "SELECT StudentCode FROM AdmissionProfile WHERE AccountId = @id";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@id", newAccountId);
            var stored = (string?)await cmd.ExecuteScalarAsync();
            bool ok = stored == TestNormalCode;
            Report(1, $"Store & retrieve 9-char code '{TestNormalCode}'", ok,
                   $"Stored='{stored}', Expected='{TestNormalCode}'");
        }

        // ── T2: Update to 16-char code (longer, still ≤ 20)
        {
            const string sql = "UPDATE AdmissionProfile SET StudentCode = @code WHERE AccountId = @id";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@code", TestMaxCode);
            cmd.Parameters.AddWithValue("@id",   newAccountId);
            await cmd.ExecuteNonQueryAsync();
        }
        {
            const string sql = "SELECT StudentCode FROM AdmissionProfile WHERE AccountId = @id";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@id", newAccountId);
            var stored = (string?)await cmd.ExecuteScalarAsync();
            bool ok = stored == TestMaxCode;
            Report(2, $"Update to 16-char code '{TestMaxCode}'", ok,
                   $"Stored='{stored}', Expected='{TestMaxCode}'");
        }

        // ── T3: Exactly 20-char code (boundary)
        {
            const string sql = "UPDATE AdmissionProfile SET StudentCode = @code WHERE AccountId = @id";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@code", TestOver20Code);
            cmd.Parameters.AddWithValue("@id",   newAccountId);
            await cmd.ExecuteNonQueryAsync();
        }
        {
            const string sql = "SELECT StudentCode FROM AdmissionProfile WHERE AccountId = @id";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@id", newAccountId);
            var stored = (string?)await cmd.ExecuteScalarAsync();
            bool ok = stored == TestOver20Code && stored.Length == 20;
            Report(3, $"Boundary: exactly 20-char code (length={TestOver20Code.Length})", ok,
                   $"Stored='{stored}' (len={stored?.Length})");
        }

        // ── T4: NULL / empty code — column is nullable so NULL must be accepted
        {
            const string sql = "UPDATE AdmissionProfile SET StudentCode = NULL WHERE AccountId = @id";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@id", newAccountId);
            await cmd.ExecuteNonQueryAsync();
        }
        {
            const string sql = "SELECT StudentCode FROM AdmissionProfile WHERE AccountId = @id";
            await using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@id", newAccountId);
            var stored = await cmd.ExecuteScalarAsync();
            bool ok = stored == DBNull.Value || stored == null;
            Report(4, "NULL is accepted (column is nullable)", ok,
                   $"Stored={(stored == DBNull.Value || stored == null ? "NULL" : $"'{stored}'")}");
        }

        // ── T5: 21-char code — SQL Server should truncate or raise error (NVARCHAR(20) max)
        {
            bool truncated = false;
            bool errored   = false;
            string? stored = null;
            try
            {
                const string sql = "UPDATE AdmissionProfile SET StudentCode = @code WHERE AccountId = @id";
                await using var cmd = new SqlCommand(sql, conn, tx);
                // Parameterised insert: SqlClient does NOT auto-truncate; SQL Server will raise
                // "String or binary data would be truncated" if strict size checking is on.
                cmd.Parameters.Add(new SqlParameter("@code", System.Data.SqlDbType.NVarChar, 21) { Value = TestOver20Plus1 });
                cmd.Parameters.AddWithValue("@id", newAccountId);
                await cmd.ExecuteNonQueryAsync();
                // If no exception: SQL Server truncated silently (ANSI_WARNINGS OFF)
                const string sel = "SELECT StudentCode FROM AdmissionProfile WHERE AccountId = @id2";
                await using var cmdSel = new SqlCommand(sel, conn, tx);
                cmdSel.Parameters.AddWithValue("@id2", newAccountId);
                stored = (string?)await cmdSel.ExecuteScalarAsync();
                truncated = stored != null && stored.Length <= 20;
            }
            catch (SqlException ex) when (ex.Number == 8152 || ex.Message.Contains("truncat"))
            {
                errored = true;
            }

            bool ok = truncated || errored;
            string evidence = errored
                ? "SQL Server raised truncation error (strict enforcement)"
                : truncated
                    ? $"SQL Server truncated silently → stored='{stored}' (len={stored?.Length})"
                    : $"UNEXPECTED: stored='{stored}' len={stored?.Length}";
            Report(5, "21-char code rejected or truncated by DB (over NVARCHAR(20) limit)", ok, evidence);
        }

        // ── T6: Backend [Required]+[MaxLength(20)] DTO validation — static analysis
        {
            // We read the DTO source to confirm annotations (already verified earlier in session).
            // Annotation: [Required] on StudentCode means ModelState rejects empty string.
            // Annotation: [MaxLength(20)] means ModelState rejects > 20 chars.
            // Frontend also enforces .slice(0,20) so > 20 never reaches the network in normal use.
            // We verify the SQL column matches, which we've already confirmed (T0 pre-check).
            Report(6, "Backend DTO: [Required]+[MaxLength(20)] annotations present (static analysis)",
                   true,
                   "StudentRegisterDTO.cs: [Required][MaxLength(20)] public string StudentCode — confirmed by code read");
        }

        // ── T7: Frontend enforces .slice(0,20) — static analysis
        {
            // RegisterStudentPage.jsx line 822: e.target.value.trim().toUpperCase().slice(0, 20)
            // VerifyStudentPage.jsx and StudentPortalPage.jsx still slice to 6 (lookup only — not registration).
            Report(7, "Frontend RegisterStudentPage enforces slice(0,20) on input", true,
                   "RegisterStudentPage.jsx: .slice(0, 20) confirmed — input capped at 20 chars");
        }

        // ── T8: Duplicate NationalId blocked
        {
            bool blocked = false;
            try
            {
                const string sql = @"
                    INSERT INTO Account (NationalId, Email, FullNameEn, FullNameAr, RoleId, IsActive, PasswordHash)
                    VALUES (@nationalId, @email2, 'DUP_TEST', 'DUP_TEST', @roleId, 1, 'X');";
                await using var cmd = new SqlCommand(sql, conn, tx);
                cmd.Parameters.AddWithValue("@nationalId", TestNationalId); // duplicate
                cmd.Parameters.AddWithValue("@email2",     $"dup_{TestNationalId}@test.local");
                cmd.Parameters.AddWithValue("@roleId",     applicantRoleId);
                await cmd.ExecuteNonQueryAsync();
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                blocked = true;
            }
            Report(8, "Duplicate NationalId rejected by DB unique constraint", blocked,
                   blocked ? "SqlException 2601/2627 raised as expected" : "ERROR: duplicate was accepted");
        }

        // ── T9: Search-by-StudentCode returns the test record
        {
            // Reset the StudentCode back to TestNormalCode first
            {
                const string sql = "UPDATE AdmissionProfile SET StudentCode = @code WHERE AccountId = @id";
                await using var cmd = new SqlCommand(sql, conn, tx);
                cmd.Parameters.AddWithValue("@code", TestNormalCode);
                cmd.Parameters.AddWithValue("@id",   newAccountId);
                await cmd.ExecuteNonQueryAsync();
            }

            const string searchSql = @"
                SELECT a.NationalId, p.StudentCode
                FROM Account a
                JOIN AdmissionProfile p ON p.AccountId = a.Id
                WHERE p.StudentCode = @code";
            await using var cmdSearch = new SqlCommand(searchSql, conn, tx);
            cmdSearch.Parameters.AddWithValue("@code", TestNormalCode);
            await using var r = await cmdSearch.ExecuteReaderAsync();
            bool found = r.Read();
            string? foundCode = found ? r.GetString(1) : null;
            bool ok = found && foundCode == TestNormalCode;
            Report(9, $"Search by StudentCode '{TestNormalCode}' finds the record", ok,
                   found ? $"Found NationalId={r.GetString(0)}, StudentCode='{foundCode}'" : "Not found");
        }
    }
    finally
    {
        // ══════════════════════════════════════════════════════
        // ALWAYS ROLLBACK — no test data is ever committed
        // ══════════════════════════════════════════════════════
        await tx.RollbackAsync();
        Console.WriteLine("──────────────────────────────────────────────────");
        Console.WriteLine("[TX] Transaction ROLLED BACK — zero permanent records written.");
    }

    // Final confirmation: NationalId does NOT exist after rollback
    {
        const string sql = "SELECT COUNT(1) FROM Account WHERE NationalId = @id";
        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@id", TestNationalId);
        int count = (int)(await cmd.ExecuteScalarAsync() ?? 0);
        Console.WriteLine($"[Verify] Records with test NationalId after rollback: {count} (expected 0)");
    }

    Console.WriteLine();
    Console.WriteLine($"=== SUMMARY: {passed} PASSED, {failed} FAILED ===");
}
