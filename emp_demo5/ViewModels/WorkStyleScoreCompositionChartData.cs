using System.Collections.Generic;

namespace emp_demo5.ViewModels
{
    public class WorkStyleScoreCompositionChartData
    {
        public List<string> Labels { get; set; } = new List<string>();
        public List<double> MedianCompetencyScores { get; set; } = new List<double>();
        public List<double> MedianKpiScores { get; set; } = new List<double>();
        public List<double> MedianAdherenceScores { get; set; } = new List<double>();
    }
}