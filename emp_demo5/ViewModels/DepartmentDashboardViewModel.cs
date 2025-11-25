// Models/ViewModels/DepartmentDashboardViewModel.cs
using emp_demo5.Models;
using System.Collections.Generic;

namespace emp_demo5.ViewModels
{
    public class DepartmentDashboardViewModel
    {
        public string DepartmentName { get; set; }
        public int TotalQuestions { get; set; }
        public ChartDataModel QuestionsPerTitleChart { get; set; }
        public ChartDataModel QuestionsPerLevelChart { get; set; }
        public ChartDataModel QuestionsPerCompetencyChart { get; set; }
        public List<KeyValuePair<string, int>> Top10FrequentQuestions { get; set; }
        public Dictionary<string, string> MostFrequentQuestionPerTitle { get; set; }
        public List<Question> AllDepartmentQuestions { get; set; }
    }

    // A helper class to structure data for Chart.js
    public class ChartDataModel
    {
        public List<string> Labels { get; set; } = new List<string>();
        public List<int> Data { get; set; } = new List<int>();
    }
}