using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;

namespace CourseStudentRegistration.Data
{
    public sealed class DatabaseHelper
    {
        private readonly string _connectionString;
        private readonly string _masterConnectionString;

        public string LastStatusMessage { get; private set; }

        public DatabaseHelper()
        {
            ConnectionStringSettings setting = ConfigurationManager.ConnectionStrings["CourseAcademyDBConnection"];
            _connectionString = setting == null
                ? @"Data Source=.;Initial Catalog=CourseAcademyDB;Integrated Security=True;MultipleActiveResultSets=True;"
                : setting.ConnectionString;

            SqlConnectionStringBuilder builder = new SqlConnectionStringBuilder(_connectionString);
            builder.InitialCatalog = "master";
            _masterConnectionString = builder.ConnectionString;
            LastStatusMessage = "Not connected";
        }

        public void EnsureDatabase()
        {
            using (SqlConnection connection = new SqlConnection(_masterConnectionString))
            {
                connection.Open();
                using (SqlCommand command = new SqlCommand(
                    "IF DB_ID(N'CourseAcademyDB') IS NULL CREATE DATABASE CourseAcademyDB;", connection))
                {
                    command.CommandTimeout = 60;
                    command.ExecuteNonQuery();
                }
            }

            using (SqlConnection connection = OpenConnection())
            {
                using (SqlCommand command = new SqlCommand(SchemaSql, connection))
                {
                    command.CommandTimeout = 90;
                    command.ExecuteNonQuery();
                }

                using (SqlTransaction transaction = connection.BeginTransaction())
                {
                    try
                    {
                        using (SqlCommand migration = new SqlCommand(LegacyMigrationSql, connection, transaction))
                        {
                            migration.CommandTimeout = 90;
                            migration.ExecuteNonQuery();
                        }
                        transaction.Commit();
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }

            LastStatusMessage = "Connected to CourseAcademyDB";
        }

        public SqlConnection OpenConnection()
        {
            SqlConnection connection = new SqlConnection(_connectionString);
            connection.Open();
            return connection;
        }

        private const string SchemaSql = @"
IF OBJECT_ID(N'dbo.Students', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Students
    (
        StudentId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Students PRIMARY KEY,
        StudentCode AS ('STU-' + RIGHT('000000' + CONVERT(VARCHAR(6), StudentId), 6)) PERSISTED,
        FullName NVARCHAR(150) NOT NULL,
        GuardianName NVARCHAR(150) NULL,
        Phone NVARCHAR(40) NOT NULL,
        AlternatePhone NVARCHAR(40) NULL,
        Email NVARCHAR(160) NULL,
        Address NVARCHAR(300) NULL,
        Notes NVARCHAR(1000) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_Students_IsActive DEFAULT(1),
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Students_CreatedAt DEFAULT(SYSDATETIME()),
        UpdatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Students_UpdatedAt DEFAULT(SYSDATETIME())
    );
    CREATE INDEX IX_Students_FullName ON dbo.Students(FullName);
    CREATE INDEX IX_Students_Phone ON dbo.Students(Phone);
END;

IF OBJECT_ID(N'dbo.Courses', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Courses
    (
        CourseId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Courses PRIMARY KEY,
        CourseCode NVARCHAR(24) NOT NULL,
        CourseName NVARCHAR(160) NOT NULL,
        DurationWeeks SMALLINT NOT NULL CONSTRAINT DF_Courses_Duration DEFAULT(8),
        DefaultFee DECIMAL(18,2) NOT NULL CONSTRAINT DF_Courses_Fee DEFAULT(0),
        DefaultCurrency CHAR(3) NOT NULL CONSTRAINT DF_Courses_Currency DEFAULT('AFN'),
        Description NVARCHAR(1000) NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_Courses_IsActive DEFAULT(1),
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Courses_CreatedAt DEFAULT(SYSDATETIME()),
        UpdatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Courses_UpdatedAt DEFAULT(SYSDATETIME()),
        CONSTRAINT UQ_Courses_Code UNIQUE(CourseCode),
        CONSTRAINT CK_Courses_Duration CHECK(DurationWeeks > 0),
        CONSTRAINT CK_Courses_Fee CHECK(DefaultFee >= 0),
        CONSTRAINT CK_Courses_Currency CHECK(DefaultCurrency IN ('AFN','USD'))
    );
    CREATE INDEX IX_Courses_Name ON dbo.Courses(CourseName);
END;

IF OBJECT_ID(N'dbo.Enrollments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Enrollments
    (
        EnrollmentId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Enrollments PRIMARY KEY,
        EnrollmentCode AS ('ENR-' + RIGHT('000000' + CONVERT(VARCHAR(6), EnrollmentId), 6)) PERSISTED,
        StudentId INT NOT NULL,
        CourseId INT NOT NULL,
        ScheduleShift NVARCHAR(80) NOT NULL,
        InstructorName NVARCHAR(150) NULL,
        EnrollDate DATE NOT NULL,
        FeeAmount DECIMAL(18,2) NOT NULL,
        FeeCurrency CHAR(3) NOT NULL,
        FeeRateToAfn DECIMAL(18,6) NOT NULL,
        FeeAmountAfn DECIMAL(18,2) NOT NULL,
        Status NVARCHAR(24) NOT NULL CONSTRAINT DF_Enrollments_Status DEFAULT(N'Active'),
        Notes NVARCHAR(1000) NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Enrollments_CreatedAt DEFAULT(SYSDATETIME()),
        CONSTRAINT FK_Enrollments_Students FOREIGN KEY(StudentId) REFERENCES dbo.Students(StudentId),
        CONSTRAINT FK_Enrollments_Courses FOREIGN KEY(CourseId) REFERENCES dbo.Courses(CourseId),
        CONSTRAINT CK_Enrollments_Fee CHECK(FeeAmount >= 0 AND FeeAmountAfn >= 0),
        CONSTRAINT CK_Enrollments_Rate CHECK(FeeRateToAfn > 0),
        CONSTRAINT CK_Enrollments_Currency CHECK(FeeCurrency IN ('AFN','USD')),
        CONSTRAINT CK_Enrollments_Status CHECK(Status IN (N'Active',N'Completed',N'Paused',N'Cancelled'))
    );
    CREATE INDEX IX_Enrollments_Student ON dbo.Enrollments(StudentId, EnrollDate DESC);
    CREATE INDEX IX_Enrollments_Course ON dbo.Enrollments(CourseId, EnrollDate DESC);
    CREATE INDEX IX_Enrollments_Status ON dbo.Enrollments(Status, EnrollDate DESC);
END;

IF COL_LENGTH(N'dbo.Enrollments', N'LegacyEnrollmentId') IS NULL
    ALTER TABLE dbo.Enrollments ADD LegacyEnrollmentId INT NULL;
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.Enrollments') AND name=N'UX_Enrollments_LegacyEnrollmentId')
    CREATE UNIQUE INDEX UX_Enrollments_LegacyEnrollmentId ON dbo.Enrollments(LegacyEnrollmentId) WHERE LegacyEnrollmentId IS NOT NULL;

IF OBJECT_ID(N'dbo.Payments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Payments
    (
        PaymentId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payments PRIMARY KEY,
        PaymentCode AS ('PAY-' + RIGHT('00000000' + CONVERT(VARCHAR(8), PaymentId), 8)) PERSISTED,
        EnrollmentId INT NOT NULL,
        Amount DECIMAL(18,2) NOT NULL,
        CurrencyCode CHAR(3) NOT NULL,
        ExchangeRateToAfn DECIMAL(18,6) NOT NULL,
        AmountAfn DECIMAL(18,2) NOT NULL,
        PaymentDate DATETIME2(0) NOT NULL,
        PaymentMethod NVARCHAR(30) NOT NULL,
        ReferenceNo NVARCHAR(80) NULL,
        Notes NVARCHAR(1000) NULL,
        CreatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_Payments_CreatedAt DEFAULT(SYSDATETIME()),
        CONSTRAINT FK_Payments_Enrollments FOREIGN KEY(EnrollmentId) REFERENCES dbo.Enrollments(EnrollmentId),
        CONSTRAINT CK_Payments_Amount CHECK(Amount > 0 AND AmountAfn > 0),
        CONSTRAINT CK_Payments_Rate CHECK(ExchangeRateToAfn > 0),
        CONSTRAINT CK_Payments_Currency CHECK(CurrencyCode IN ('AFN','USD'))
    );
    CREATE INDEX IX_Payments_Enrollment ON dbo.Payments(EnrollmentId, PaymentDate DESC);
    CREATE INDEX IX_Payments_Date ON dbo.Payments(PaymentDate DESC);
END;

IF OBJECT_ID(N'dbo.AppSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppSettings
    (
        SettingKey NVARCHAR(80) NOT NULL CONSTRAINT PK_AppSettings PRIMARY KEY,
        SettingValue NVARCHAR(300) NOT NULL,
        UpdatedAt DATETIME2(0) NOT NULL CONSTRAINT DF_AppSettings_UpdatedAt DEFAULT(SYSDATETIME())
    );
END;

IF NOT EXISTS(SELECT 1 FROM dbo.AppSettings WHERE SettingKey=N'Language')
    INSERT dbo.AppSettings(SettingKey,SettingValue) VALUES(N'Language',N'fa-AF');
IF NOT EXISTS(SELECT 1 FROM dbo.AppSettings WHERE SettingKey=N'DisplayCurrency')
    INSERT dbo.AppSettings(SettingKey,SettingValue) VALUES(N'DisplayCurrency',N'AFN');
IF NOT EXISTS(SELECT 1 FROM dbo.AppSettings WHERE SettingKey=N'UsdToAfn')
    INSERT dbo.AppSettings(SettingKey,SettingValue) VALUES(N'UsdToAfn',N'66.80');
";

        private const string LegacyMigrationSql = @"
IF OBJECT_ID(N'dbo.StudentEnrollments', N'U') IS NOT NULL
   AND NOT EXISTS(SELECT 1 FROM dbo.AppSettings WHERE SettingKey=N'LegacyStudentEnrollmentsImported')
BEGIN
    ;WITH LegacyStudents AS
    (
        SELECT DISTINCT
            COALESCE(NULLIF(LTRIM(RTRIM(StudentName)), N''), N'ثبت‌نشده') AS FullName,
            COALESCE(NULLIF(LTRIM(RTRIM(Phone)), N''), N'—') AS Phone
        FROM dbo.StudentEnrollments
    )
    INSERT dbo.Students(FullName, Phone)
    SELECT src.FullName, src.Phone
    FROM LegacyStudents src
    WHERE NOT EXISTS
    (
        SELECT 1 FROM dbo.Students currentStudent
        WHERE currentStudent.FullName=src.FullName AND currentStudent.Phone=src.Phone
    );

    ;WITH LegacyCourses AS
    (
        SELECT
            COALESCE(NULLIF(LTRIM(RTRIM(CourseName)), N''), N'کورس ثبت‌نشده') AS CourseName,
            MAX(CASE WHEN CourseFee < 0 THEN 0 ELSE CourseFee END) AS DefaultFee
        FROM dbo.StudentEnrollments
        GROUP BY COALESCE(NULLIF(LTRIM(RTRIM(CourseName)), N''), N'کورس ثبت‌نشده')
    ), NumberedCourses AS
    (
        SELECT CourseName, DefaultFee,
               ROW_NUMBER() OVER(ORDER BY CourseName) AS RowNumber
        FROM LegacyCourses
    )
    INSERT dbo.Courses(CourseCode, CourseName, DurationWeeks, DefaultFee, DefaultCurrency, Description)
    SELECT 'OLD-' + RIGHT('000000' + CONVERT(VARCHAR(6), RowNumber), 6),
           src.CourseName, 8, src.DefaultFee, 'AFN', N'انتقال‌یافته از نسخه قبلی برنامه'
    FROM NumberedCourses src
    WHERE NOT EXISTS(SELECT 1 FROM dbo.Courses c WHERE c.CourseName=src.CourseName);

    INSERT dbo.Enrollments
    (
        LegacyEnrollmentId, StudentId, CourseId, ScheduleShift, InstructorName, EnrollDate,
        FeeAmount, FeeCurrency, FeeRateToAfn, FeeAmountAfn, Status, Notes
    )
    SELECT
        oldRow.EnrollmentID,
        student.StudentId,
        course.CourseId,
        COALESCE(NULLIF(LTRIM(RTRIM(oldRow.ScheduleShift)), N''), N'—'),
        oldRow.InstructorName,
        COALESCE(CONVERT(DATE, oldRow.EnrollDate), CONVERT(DATE, GETDATE())),
        CASE WHEN oldRow.CourseFee < 0 THEN 0 ELSE oldRow.CourseFee END,
        'AFN', 1,
        CASE WHEN oldRow.CourseFee < 0 THEN 0 ELSE oldRow.CourseFee END,
        CASE UPPER(LTRIM(RTRIM(oldRow.Status)))
            WHEN 'COMPLETED' THEN N'Completed'
            WHEN 'PAUSED' THEN N'Paused'
            WHEN 'CANCELLED' THEN N'Cancelled'
            ELSE N'Active'
        END,
        N'Imported from legacy StudentEnrollments table.'
    FROM dbo.StudentEnrollments oldRow
    CROSS APPLY
    (
        SELECT TOP (1) StudentId FROM dbo.Students
        WHERE FullName=COALESCE(NULLIF(LTRIM(RTRIM(oldRow.StudentName)), N''), N'ثبت‌نشده')
          AND Phone=COALESCE(NULLIF(LTRIM(RTRIM(oldRow.Phone)), N''), N'—')
        ORDER BY StudentId
    ) student
    CROSS APPLY
    (
        SELECT TOP (1) CourseId FROM dbo.Courses
        WHERE CourseName=COALESCE(NULLIF(LTRIM(RTRIM(oldRow.CourseName)), N''), N'کورس ثبت‌نشده')
        ORDER BY CourseId
    ) course
    WHERE NOT EXISTS
    (
        SELECT 1 FROM dbo.Enrollments e WHERE e.LegacyEnrollmentId=oldRow.EnrollmentID
    );

    INSERT dbo.Payments
    (
        EnrollmentId, Amount, CurrencyCode, ExchangeRateToAfn, AmountAfn,
        PaymentDate, PaymentMethod, ReferenceNo, Notes
    )
    SELECT
        e.EnrollmentId,
        oldRow.PaidAmount,
        'AFN', 1, oldRow.PaidAmount,
        COALESCE(oldRow.EnrollDate, GETDATE()),
        N'Legacy import',
        'OLD-' + CONVERT(VARCHAR(20), oldRow.EnrollmentID),
        N'Imported total paid from the old app. The old format did not store payment dates, currency or exchange rates; the amount is carried over as AFN.'
    FROM dbo.StudentEnrollments oldRow
    INNER JOIN dbo.Enrollments e ON e.LegacyEnrollmentId=oldRow.EnrollmentID
    WHERE oldRow.PaidAmount > 0
      AND NOT EXISTS(SELECT 1 FROM dbo.Payments p WHERE p.ReferenceNo='OLD-' + CONVERT(VARCHAR(20), oldRow.EnrollmentID));

    INSERT dbo.AppSettings(SettingKey, SettingValue)
    VALUES(N'LegacyStudentEnrollmentsImported', N'1');
END;
";

        public DataTable GetStudents(string search)
        {
            const string sql = @"SELECT StudentId, StudentCode, FullName, GuardianName, Phone, AlternatePhone,
Email, Address, Notes, IsActive, CreatedAt FROM dbo.Students
WHERE (@Search=N'' OR FullName LIKE @Like OR Phone LIKE @Like OR StudentCode LIKE @Like)
ORDER BY IsActive DESC, FullName;";
            return Query(sql, P("@Search", search ?? ""), P("@Like", "%" + (search ?? "") + "%"));
        }

        public int SaveStudent(int id, string fullName, string guardian, string phone, string alternatePhone,
            string email, string address, string notes)
        {
            if (id <= 0)
            {
                const string sql = @"INSERT dbo.Students(FullName,GuardianName,Phone,AlternatePhone,Email,Address,Notes)
VALUES(@Name,@Guardian,@Phone,@Alt,@Email,@Address,@Notes); SELECT CAST(SCOPE_IDENTITY() AS INT);";
                return ExecuteScalarInt(sql, StudentParameters(fullName, guardian, phone, alternatePhone, email, address, notes));
            }

            const string update = @"UPDATE dbo.Students SET FullName=@Name,GuardianName=@Guardian,Phone=@Phone,
AlternatePhone=@Alt,Email=@Email,Address=@Address,Notes=@Notes,UpdatedAt=SYSDATETIME() WHERE StudentId=@Id;";
            Execute(update, StudentParameters(fullName, guardian, phone, alternatePhone, email, address, notes, P("@Id", id)));
            return id;
        }

        public void SetStudentActive(int studentId, bool active)
        {
            Execute("UPDATE dbo.Students SET IsActive=@Active,UpdatedAt=SYSDATETIME() WHERE StudentId=@Id;",
                P("@Active", active), P("@Id", studentId));
        }

        public DataTable GetCourses(string search)
        {
            const string sql = @"SELECT CourseId,CourseCode,CourseName,DurationWeeks,DefaultFee,DefaultCurrency,
Description,IsActive,CreatedAt FROM dbo.Courses
WHERE (@Search=N'' OR CourseName LIKE @Like OR CourseCode LIKE @Like)
ORDER BY IsActive DESC,CourseName;";
            return Query(sql, P("@Search", search ?? ""), P("@Like", "%" + (search ?? "") + "%"));
        }

        public int SaveCourse(int id, string code, string name, int durationWeeks, decimal fee,
            string currency, string description)
        {
            if (id <= 0)
            {
                const string sql = @"INSERT dbo.Courses(CourseCode,CourseName,DurationWeeks,DefaultFee,DefaultCurrency,Description)
VALUES(@Code,@Name,@Duration,@Fee,@Currency,@Description); SELECT CAST(SCOPE_IDENTITY() AS INT);";
                return ExecuteScalarInt(sql, CourseParameters(code, name, durationWeeks, fee, currency, description));
            }

            const string update = @"UPDATE dbo.Courses SET CourseCode=@Code,CourseName=@Name,DurationWeeks=@Duration,
DefaultFee=@Fee,DefaultCurrency=@Currency,Description=@Description,UpdatedAt=SYSDATETIME() WHERE CourseId=@Id;";
            Execute(update, CourseParameters(code, name, durationWeeks, fee, currency, description, P("@Id", id)));
            return id;
        }

        public void SetCourseActive(int courseId, bool active)
        {
            Execute("UPDATE dbo.Courses SET IsActive=@Active,UpdatedAt=SYSDATETIME() WHERE CourseId=@Id;",
                P("@Active", active), P("@Id", courseId));
        }

        public DataTable GetStudentChoices()
        {
            return Query("SELECT StudentId,StudentCode + N'  |  ' + FullName AS DisplayName FROM dbo.Students WHERE IsActive=1 ORDER BY FullName;");
        }

        public DataTable GetCourseChoices()
        {
            return Query("SELECT CourseId,CourseCode + N'  |  ' + CourseName AS DisplayName,DefaultFee,DefaultCurrency FROM dbo.Courses WHERE IsActive=1 ORDER BY CourseName;");
        }

        public int CreateEnrollment(int studentId, int courseId, string shift, string instructor, DateTime date,
            decimal fee, string currency, decimal rateToAfn, string status, string notes)
        {
            if (fee < 0) throw new InvalidOperationException("Course fee cannot be negative.");
            if (rateToAfn <= 0) throw new InvalidOperationException("The exchange rate must be greater than zero.");
            decimal feeAfn = Math.Round(fee * rateToAfn, 2, MidpointRounding.AwayFromZero);
            const string sql = @"INSERT dbo.Enrollments(StudentId,CourseId,ScheduleShift,InstructorName,EnrollDate,
FeeAmount,FeeCurrency,FeeRateToAfn,FeeAmountAfn,Status,Notes)
VALUES(@Student,@Course,@Shift,@Instructor,@Date,@Fee,@Currency,@Rate,@FeeAfn,@Status,@Notes);
SELECT CAST(SCOPE_IDENTITY() AS INT);";
            return ExecuteScalarInt(sql,
                P("@Student", studentId), P("@Course", courseId), P("@Shift", shift), P("@Instructor", instructor),
                P("@Date", date.Date), P("@Fee", fee), P("@Currency", currency), P("@Rate", rateToAfn),
                P("@FeeAfn", feeAfn), P("@Status", status), P("@Notes", notes));
        }

        public DataTable GetEnrollments(string search)
        {
            const string sql = @"SELECT e.EnrollmentId,e.EnrollmentCode,e.StudentId,s.StudentCode,s.FullName,
s.Phone,c.CourseId,c.CourseCode,c.CourseName,e.ScheduleShift,e.InstructorName,e.EnrollDate,
e.FeeAmount,e.FeeCurrency,e.FeeRateToAfn,e.FeeAmountAfn,e.Status,
ISNULL(p.PaidAfn,0) AS PaidAfn,
CASE WHEN e.FeeAmountAfn-ISNULL(p.PaidAfn,0)<0 THEN 0 ELSE e.FeeAmountAfn-ISNULL(p.PaidAfn,0) END AS BalanceAfn
FROM dbo.Enrollments e
INNER JOIN dbo.Students s ON s.StudentId=e.StudentId
INNER JOIN dbo.Courses c ON c.CourseId=e.CourseId
OUTER APPLY(SELECT SUM(AmountAfn) AS PaidAfn FROM dbo.Payments WHERE EnrollmentId=e.EnrollmentId) p
WHERE (@Search=N'' OR s.FullName LIKE @Like OR s.Phone LIKE @Like OR c.CourseName LIKE @Like OR e.EnrollmentCode LIKE @Like)
ORDER BY e.EnrollDate DESC,e.EnrollmentId DESC;";
            return Query(sql, P("@Search", search ?? ""), P("@Like", "%" + (search ?? "") + "%"));
        }


        public DataTable GetEnrollmentSlip(int enrollmentId)
        {
            const string sql = @"SELECT e.EnrollmentId,e.EnrollmentCode,s.FullName,s.Phone,c.CourseName,
e.ScheduleShift,e.InstructorName,e.EnrollDate,e.Status,e.FeeAmountAfn,
ISNULL(p.PaidAfn,0) AS PaidAfn,
CASE WHEN e.FeeAmountAfn-ISNULL(p.PaidAfn,0)<0 THEN 0 ELSE e.FeeAmountAfn-ISNULL(p.PaidAfn,0) END AS BalanceAfn
FROM dbo.Enrollments e INNER JOIN dbo.Students s ON s.StudentId=e.StudentId
INNER JOIN dbo.Courses c ON c.CourseId=e.CourseId
OUTER APPLY(SELECT SUM(AmountAfn) AS PaidAfn FROM dbo.Payments WHERE EnrollmentId=e.EnrollmentId) p
WHERE e.EnrollmentId=@Id;";
            return Query(sql, P("@Id", enrollmentId));
        }

        public DataTable GetPaymentEnrollmentChoices()
        {
            const string sql = @"SELECT e.EnrollmentId,
e.EnrollmentCode + N' | ' + s.FullName + N' | ' + c.CourseName AS DisplayName,
e.FeeAmountAfn-ISNULL(p.PaidAfn,0) AS BalanceAfn
FROM dbo.Enrollments e INNER JOIN dbo.Students s ON s.StudentId=e.StudentId
INNER JOIN dbo.Courses c ON c.CourseId=e.CourseId
OUTER APPLY(SELECT SUM(AmountAfn) AS PaidAfn FROM dbo.Payments WHERE EnrollmentId=e.EnrollmentId) p
WHERE e.Status<>N'Cancelled' AND e.FeeAmountAfn-ISNULL(p.PaidAfn,0)>0
ORDER BY e.EnrollDate DESC,e.EnrollmentId DESC;";
            return Query(sql);
        }

        public long AddPayment(int enrollmentId, decimal amount, string currency, decimal exchangeRate,
            DateTime paymentDate, string method, string reference, string notes)
        {
            if (amount <= 0) throw new InvalidOperationException("Payment amount must be greater than zero.");
            if (exchangeRate <= 0) throw new InvalidOperationException("The exchange rate must be greater than zero.");
            decimal amountAfn = Math.Round(amount * exchangeRate, 2, MidpointRounding.AwayFromZero);

            using (SqlConnection connection = OpenConnection())
            using (SqlTransaction transaction = connection.BeginTransaction(IsolationLevel.Serializable))
            {
                try
                {
                    const string balanceSql = @"SELECT e.FeeAmountAfn-ISNULL(SUM(p.AmountAfn),0)
FROM dbo.Enrollments e WITH(UPDLOCK,HOLDLOCK)
LEFT JOIN dbo.Payments p WITH(UPDLOCK,HOLDLOCK) ON p.EnrollmentId=e.EnrollmentId
WHERE e.EnrollmentId=@EnrollmentId AND e.Status<>N'Cancelled' GROUP BY e.FeeAmountAfn;";
                    decimal balance;
                    using (SqlCommand check = new SqlCommand(balanceSql, connection, transaction))
                    {
                        check.Parameters.Add("@EnrollmentId", SqlDbType.Int).Value = enrollmentId;
                        object result = check.ExecuteScalar();
                        if (result == null || result == DBNull.Value)
                            throw new InvalidOperationException("The selected registration was not found.");
                        balance = Convert.ToDecimal(result, CultureInfo.InvariantCulture);
                    }

                    if (amountAfn > balance)
                        throw new InvalidOperationException("This payment is more than the remaining balance.");

                    const string insertSql = @"INSERT dbo.Payments(EnrollmentId,Amount,CurrencyCode,ExchangeRateToAfn,
AmountAfn,PaymentDate,PaymentMethod,ReferenceNo,Notes)
VALUES(@EnrollmentId,@Amount,@Currency,@Rate,@AmountAfn,@Date,@Method,@Reference,@Notes);
SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";
                    long paymentId;
                    using (SqlCommand command = new SqlCommand(insertSql, connection, transaction))
                    {
                        Add(command, "@EnrollmentId", enrollmentId);
                        Add(command, "@Amount", amount);
                        Add(command, "@Currency", currency);
                        Add(command, "@Rate", exchangeRate);
                        Add(command, "@AmountAfn", amountAfn);
                        Add(command, "@Date", paymentDate);
                        Add(command, "@Method", method);
                        Add(command, "@Reference", reference);
                        Add(command, "@Notes", notes);
                        paymentId = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
                    }

                    transaction.Commit();
                    return paymentId;
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }
        }

        public DataTable GetPayments(string search, int topRows)
        {
            string top = topRows > 0 ? "TOP (" + topRows.ToString(CultureInfo.InvariantCulture) + ") " : "";
            string sql = @"SELECT " + top + @"p.PaymentId,p.PaymentCode,p.EnrollmentId,e.EnrollmentCode,s.FullName,
c.CourseName,p.Amount,p.CurrencyCode,p.ExchangeRateToAfn,p.AmountAfn,p.PaymentDate,p.PaymentMethod,
p.ReferenceNo,p.Notes
FROM dbo.Payments p INNER JOIN dbo.Enrollments e ON e.EnrollmentId=p.EnrollmentId
INNER JOIN dbo.Students s ON s.StudentId=e.StudentId
INNER JOIN dbo.Courses c ON c.CourseId=e.CourseId
WHERE (@Search=N'' OR s.FullName LIKE @Like OR p.PaymentCode LIKE @Like OR p.ReferenceNo LIKE @Like OR c.CourseName LIKE @Like)
ORDER BY p.PaymentDate DESC,p.PaymentId DESC;";
            return Query(sql, P("@Search", search ?? ""), P("@Like", "%" + (search ?? "") + "%"));
        }

        public DashboardStats GetDashboardStats()
        {
            const string sql = @"SELECT
(SELECT COUNT(*) FROM dbo.Students WHERE IsActive=1) AS Students,
(SELECT COUNT(*) FROM dbo.Courses WHERE IsActive=1) AS Courses,
(SELECT COUNT(*) FROM dbo.Enrollments WHERE Status=N'Active') AS ActiveEnrollments,
(SELECT ISNULL(SUM(CASE WHEN e.FeeAmountAfn-ISNULL(p.PaidAfn,0)>0
                           THEN e.FeeAmountAfn-ISNULL(p.PaidAfn,0) ELSE 0 END),0)
 FROM dbo.Enrollments e
 OUTER APPLY(SELECT SUM(AmountAfn) AS PaidAfn FROM dbo.Payments WHERE EnrollmentId=e.EnrollmentId) p
 WHERE e.Status<>N'Cancelled') AS OutstandingAfn,
(SELECT ISNULL(SUM(AmountAfn),0) FROM dbo.Payments) AS CollectedAfn;";
            DataTable table = Query(sql);
            DataRow row = table.Rows[0];
            return new DashboardStats
            {
                Students = Convert.ToInt32(row["Students"]),
                Courses = Convert.ToInt32(row["Courses"]),
                ActiveEnrollments = Convert.ToInt32(row["ActiveEnrollments"]),
                OutstandingAfn = Convert.ToDecimal(row["OutstandingAfn"]),
                CollectedAfn = Convert.ToDecimal(row["CollectedAfn"])
            };
        }

        public DataTable GetOutstandingReport(string search)
        {
            const string sql = @"SELECT e.EnrollmentId,e.EnrollmentCode,s.StudentCode,s.FullName,s.Phone,c.CourseName,
e.EnrollDate,e.FeeAmountAfn,ISNULL(p.PaidAfn,0) AS PaidAfn,
e.FeeAmountAfn-ISNULL(p.PaidAfn,0) AS BalanceAfn,e.Status
FROM dbo.Enrollments e INNER JOIN dbo.Students s ON s.StudentId=e.StudentId
INNER JOIN dbo.Courses c ON c.CourseId=e.CourseId
OUTER APPLY(SELECT SUM(AmountAfn) AS PaidAfn FROM dbo.Payments WHERE EnrollmentId=e.EnrollmentId) p
WHERE e.Status<>N'Cancelled' AND e.FeeAmountAfn-ISNULL(p.PaidAfn,0)>0
AND (@Search=N'' OR s.FullName LIKE @Like OR c.CourseName LIKE @Like OR s.Phone LIKE @Like)
ORDER BY e.EnrollDate DESC;";
            return Query(sql, P("@Search", search ?? ""), P("@Like", "%" + (search ?? "") + "%"));
        }

        public string GetSetting(string key, string fallback)
        {
            DataTable table = Query("SELECT SettingValue FROM dbo.AppSettings WHERE SettingKey=@Key;", P("@Key", key));
            return table.Rows.Count == 0 ? fallback : Convert.ToString(table.Rows[0][0], CultureInfo.InvariantCulture);
        }

        public void SaveSettings(string language, string displayCurrency, decimal usdToAfn)
        {
            if (usdToAfn <= 0) throw new InvalidOperationException("The USD exchange rate must be greater than zero.");
            using (SqlConnection connection = OpenConnection())
            using (SqlTransaction transaction = connection.BeginTransaction())
            {
                try
                {
                    SaveSetting(connection, transaction, "Language", language);
                    SaveSetting(connection, transaction, "DisplayCurrency", displayCurrency);
                    SaveSetting(connection, transaction, "UsdToAfn", usdToAfn.ToString("0.0000", CultureInfo.InvariantCulture));
                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }
        }

        private static void SaveSetting(SqlConnection connection, SqlTransaction transaction, string key, string value)
        {
            const string sql = @"UPDATE dbo.AppSettings SET SettingValue=@Value,UpdatedAt=SYSDATETIME() WHERE SettingKey=@Key;
IF @@ROWCOUNT=0 INSERT dbo.AppSettings(SettingKey,SettingValue) VALUES(@Key,@Value);";
            using (SqlCommand command = new SqlCommand(sql, connection, transaction))
            {
                Add(command, "@Key", key);
                Add(command, "@Value", value);
                command.ExecuteNonQuery();
            }
        }

        private DataTable Query(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection connection = OpenConnection())
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.CommandTimeout = 45;
                if (parameters != null) command.Parameters.AddRange(parameters);
                using (SqlDataAdapter adapter = new SqlDataAdapter(command))
                {
                    DataTable table = new DataTable();
                    adapter.Fill(table);
                    return table;
                }
            }
        }

        private void Execute(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection connection = OpenConnection())
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                if (parameters != null) command.Parameters.AddRange(parameters);
                command.ExecuteNonQuery();
            }
        }

        private int ExecuteScalarInt(string sql, params SqlParameter[] parameters)
        {
            using (SqlConnection connection = OpenConnection())
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                if (parameters != null) command.Parameters.AddRange(parameters);
                return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
        }

        private static SqlParameter[] StudentParameters(string name, string guardian, string phone, string alt,
            string email, string address, string notes, params SqlParameter[] extra)
        {
            SqlParameter[] basic = new[]
            {
                P("@Name", name), P("@Guardian", guardian), P("@Phone", phone), P("@Alt", alt),
                P("@Email", email), P("@Address", address), P("@Notes", notes)
            };
            return Combine(basic, extra);
        }

        private static SqlParameter[] CourseParameters(string code, string name, int duration, decimal fee,
            string currency, string description, params SqlParameter[] extra)
        {
            SqlParameter[] basic = new[]
            {
                P("@Code", code), P("@Name", name), P("@Duration", duration), P("@Fee", fee),
                P("@Currency", currency), P("@Description", description)
            };
            return Combine(basic, extra);
        }

        private static SqlParameter[] Combine(SqlParameter[] first, SqlParameter[] second)
        {
            if (second == null || second.Length == 0) return first;
            SqlParameter[] result = new SqlParameter[first.Length + second.Length];
            Array.Copy(first, result, first.Length);
            Array.Copy(second, 0, result, first.Length, second.Length);
            return result;
        }

        private static SqlParameter P(string name, object value)
        {
            return new SqlParameter(name, value ?? (object)DBNull.Value);
        }

        private static void Add(SqlCommand command, string name, object value)
        {
            command.Parameters.Add(new SqlParameter(name, value ?? (object)DBNull.Value));
        }
    }
}
