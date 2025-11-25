namespace emp_demo5.ViewModels
{
    // Helper class for Chart.js scatter plot data points {x, y}
    public class PromotionScatterPoint
    {
        public double x { get; set; } // Years of Service
        public int y { get; set; }    // Promotion Status (0 for No, 1 for Yes)
        public string employeeName { get; set; } // ADD THIS LINE
        public string Level { get; set; } // CHANGED: Was Title


    }
}