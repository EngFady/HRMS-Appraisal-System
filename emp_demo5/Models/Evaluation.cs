using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace emp_demo5.Models
{
    // This is the new model to store the manager's answers for each evaluation.


    public enum WorkflowStatus
    {
        Draft = 0,
        InProgress = 1,
        Completed = 2
    }


    public enum SalaryAdjustmentOption
    {
        
        Nothing = 0,

        [Display(Name = "5%")]
        FivePercent = 5,

        [Display(Name = "10%")]
        TenPercent = 10
    }
    public class Evaluation
    {
        [Key]
        public int Id { get; set; }

        // A unique identifier to group all answers of the same evaluation together.
        [Required]
        public Guid SubmissionIdentifier { get; set; }

        // Information about who is being evaluated and by whom.
        [Required]
        public int EmployeeHrCode { get; set; }
        [Required]
        public int EvaluatorHrCode { get; set; }

        // The date the evaluation was submitted.
        [Required]
        public DateTime EvaluationDate { get; set; }

        // The type of the original question ("Competency" or "KPI").
        [Required]
        [StringLength(50)]
        public string ItemType { get; set; }

        // The ID of the original record from the Form or KpiForm table.
        [Required]
        public int OriginalRecordId { get; set; }

        // --- The actual answers provided by the manager ---

        // For Competency items
        public int? Rating { get; set; } // The score (e.g., 0-5)

        // For KPI items
        public int? ActualScore { get; set; } // The actual achieved score

        // Common for both types
        [StringLength(2000)]
        public string? Comment { get; set; }

        // --- New Properties for Submission and Confirmation ---

        /// <summary>
        /// Gets or sets a value indicating whether the manager has submitted the evaluation. (0 = false, 1 = true)
        /// </summary>
        public int IsSubmitted { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether the employee has confirmed the evaluation. (0 = false, 1 = true)
        /// </summary>
        public int IsConfirmed { get; set; }

        /// <summary>
        /// The date the employee confirmed the evaluation.
        /// </summary>
        public DateTime? ConfirmationDate { get; set; }

        // =====================================================================
        // === NEWLY ADDED PROPERTIES ==========================================
        // =====================================================================

        /// <summary>
        /// Recommendation for promotion flag. Stored as 0 (No) or 1 (Yes) for Oracle compatibility.
        /// </summary>
        public int RecommendToPromote { get; set; }


        [StringLength(4000)]
        public string? PromotionJustification { get; set; }
        /// <summary>
        /// Plans developed to build on present strengths.
        /// </summary>
        [StringLength(4000)]
        public string? PlansAchieved { get; set; }

        /// <summary>
        /// Plans established to work on areas requiring improvement.
        /// </summary>
        [StringLength(4000)]
        public string? PlansImprovement { get; set; }



        // It will  be used to store the values for the conditions if the employee need some courses 
        [StringLength(4000)]
        public string? Recommomendations { get; set; }



        //[StringLength(4000)]
        //public string? OtherRecommendations { get; set; }

        public SalaryAdjustmentOption SalaryAdjustment { get; set; }



        [Required]
        public int CurrentApproverHrCode { get; set; }

        [Required]
        public int WorkflowStatus { get; set; } = (int)emp_demo5.Models.WorkflowStatus.InProgress;



        /// <summary>
        /// Status of the promotion request: 0 = Pending, 1 = Approved, 2 = Rejected
        /// </summary>
        public int PromotionStatus { get; set; } = 0;

        /// <summary>
        /// Date when the promotion was approved or rejected
        /// </summary>
        public DateTime? PromotionDecisionDate { get; set; }

        /// <summary>
        /// Reason for rejecting the promotion request
        /// </summary>
        [StringLength(4000)]
        public string? PromotionRejectionReason { get; set; }

        /// <summary>
        /// HR Code of the manager who approved/rejected the promotion
        /// </summary>
        public int? PromotionDecisionBy { get; set; }

        /// <summary>
        /// HR Code of the manager responsible for promotion decisions
        /// </summary>
        public int? PromotionApproverHrCode { get; set; }




        //هنضيف النتتغيرات بتاعت السالاري انا زهقت 
        // تعديل 
        //ريال مدريد جاب الجون التالت
        public int SalaryAdjustmentStatus { get; set; } = 0;
        public DateTime? SalaryAdjustmentDecisionDate { get; set; }
        [StringLength(4000)]
        public string? SalaryAdjustmentRejectionReason { get; set; }
        public int? SalaryAdjustmentDecisionBy { get; set; }

        public int? SalaryAdjustmentApproverHrCode { get; set; }



        public int? SecondPromotionApproverHrCode { get; set; }

        public int? SecondSalaryAdjustmentApproverHrCode { get; set; }

        public int? PromotionRecommendedByHrCode { get; set; }

        [StringLength(255)]
        public string? PromotionRecommendedByName { get; set; }

        public DateTime? PromotionRecommendedDate { get; set; }


        public int? SalaryAdjustementRecommendByHrCode { get; set; }

        [StringLength(255)]
        public string? SalaryAdjustementRecommendByName { get; set; }

        public DateTime? SalaryAdjustementRecommendedDate { get; set; }





    }
}