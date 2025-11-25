// Models/ViewModels/DepartmentReportViewModel.cs
namespace emp_demo5.ViewModels
{
    public class DepartmentReportViewModel
    {
        public string DepartmentName { get; set; }
        public int QuestionCount { get; set; }
        public int UniqueLevelCount { get; set; }
        public int UniqueTitleCount { get; set; }
        public int UniqueCompetencyCount { get; set; }
    }
}