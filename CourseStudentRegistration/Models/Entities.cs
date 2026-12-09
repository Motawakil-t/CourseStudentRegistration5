using System;

namespace CourseStudentRegistration.Models
{
    public sealed class StudentRecord
    {
        public int StudentId { get; set; }
        public string FullName { get; set; }
        public string GuardianName { get; set; }
        public string Phone { get; set; }
        public string AlternatePhone { get; set; }
        public string Email { get; set; }
        public string Address { get; set; }
        public string Notes { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed class CourseRecord
    {
        public int CourseId { get; set; }
        public string CourseCode { get; set; }
        public string CourseName { get; set; }
        public int DurationWeeks { get; set; }
        public decimal DefaultFee { get; set; }
        public string DefaultCurrency { get; set; }
        public string Description { get; set; }
        public bool IsActive { get; set; }
    }

    public sealed class DashboardStats
    {
        public int Students { get; set; }
        public int Courses { get; set; }
        public int ActiveEnrollments { get; set; }
        public decimal OutstandingAfn { get; set; }
        public decimal CollectedAfn { get; set; }
    }
}
