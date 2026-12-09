Course Registration Manager
============================

Platform
--------
C# Windows Forms, .NET Framework 4.6.1, Visual Studio 2017 (15.9 recommended).

Open and build
--------------
GitHub Actions: the project includes .github/workflows/build.yml. The project
references Microsoft.NETFramework.ReferenceAssemblies 1.0.3 as a private NuGet
build dependency. MSBuild /restore downloads the .NET Framework 4.6.1 reference
assemblies before compilation, so Windows Server 2022 runners do not need the
4.6.1 Developer Pack preinstalled.

Local Visual Studio: open CourseStudentRegistration.sln, allow NuGet package
restore, select Release / Any CPU, then Build > Build Solution.
Run the application from bin\Release\CourseStudentRegistration.exe.

Database
--------
The application creates CourseAcademyDB and its tables on first start. The default connection follows the original project and uses the local SQL Server
default instance (`Data Source=.`). If your SQL Server uses another instance, or you
use LocalDB, edit the CourseAcademyDBConnection entry in App.config accordingly.

The database has separate Students, Courses, Enrollments, Payments and AppSettings
tables. Student and course records can be archived instead of deleted. Payment
rows are append-only in the application. Each payment stores its original currency,
exchange rate and AFN equivalent, so later rate changes do not rewrite history.

Currencies
----------
AFN and USD are supported. The starting display rate is 1 USD = 66.80 AFN and can
be updated in Settings. This is an editable starting value, not a live exchange quote.

Languages
---------
Dari, Pashto and English are available. The default language is Dari.

Vazirmatn font
--------------
The application checks for Assets\Vazirmatn-400.ttf and Assets\Vazirmatn-700.ttf.
Copy these two files from the Vazirmatn folder in the original user-supplied ZIP into
CourseStudentRegistration\Assets before building. If they are not present, the
application falls back to an installed Vazirmatn font or Tahoma.

UI direction
------------
The interface uses the supplied navy/blue/cyan palette (#0D3E7C, #1579E6, #5BAFF9),
right-to-left layouts for Dari and Pashto, subdued glass-like surfaces and clear
high-contrast tables. Windows Forms does not expose Apple's native Liquid Glass
material, so the app uses a custom GDI+ glass-inspired treatment rather than claiming
native iOS blur or platform effects.

Data safety notes
-----------------
The app does not clear or rebuild the database during synchronization. Back up the existing `CourseAcademyDB` before the first launch. When the old
`dbo.StudentEnrollments` table exists, its records are imported once into the new tables;
the old table is left in place.
Because the old format did not store payment currency or exchange rates, each old
`PaidAmount` is imported as AFN and marked `Legacy import`. Registration fees and new
payments are recorded in AFN equivalents at the exchange rate that applied when the
record was made. Payments cannot be silently overwritten by editing a
student or course. Use SQL Server backups as part of routine administration.
