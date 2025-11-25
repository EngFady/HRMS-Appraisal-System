using emp_demo5.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;


namespace emp_demo5.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Employee> Employees { get; set; }
        public DbSet<BioData> BioData { get; set; }
        public DbSet<PiriorAppresial> PiriorAppresials { get; set; } // Added PiriorAppresial DbSet
        public DbSet<Question> Questions { get; set; }
        public DbSet<Form> Forms { get; set; }
        public DbSet<Kpi> Kpis { get; set; }
        public DbSet<KpiForm> KpiForms { get; set; }
        public DbSet<Evaluation> Evaluations { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<UserPermission> UserPermissions { get; set; }
        public DbSet<Adherence> Adherences { get; set; }
        public DbSet<AdherenceScore> AdherenceScores { get; set; }
        public DbSet<FormAssignment> FormAssignments { get; set; }
        public DbSet<AppSetting> AppSettings { get; set; }
        public DbSet<SalaryUpload> SalaryUploads { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // =====================================================================
            // === CRITICAL ORACLE BOOLEAN FIX ====================================
            // Configure boolean value converter BEFORE entity configurations
            var boolToIntConverter = new BoolToZeroOneConverter<int>();
            // =====================================================================

            #region Entity Mappings

            modelBuilder.Entity<Employee>(entity =>
            {
                entity.ToTable("Employees");

                // Map all properties to their exact, case-sensitive column names
                entity.Property(e => e.Id).HasColumnName("Id");
                entity.Property(e => e.HrCode).HasColumnName("HrCode");
                entity.Property(e => e.FullName).HasColumnName("FullName");
                entity.Property(e => e.Email).HasColumnName("Email");
                entity.Property(e => e.StartingDate).HasColumnName("StartingDate");
                entity.Property(e => e.Sector).HasColumnName("Sector");
                entity.Property(e => e.Department).HasColumnName("Department");
                entity.Property(e => e.Unit).HasColumnName("Unit");
                entity.Property(e => e.Title).HasColumnName("Title");
                entity.Property(e => e.Level).HasColumnName("Level");
                entity.Property(e => e.DepartmentManagerHrCode).HasColumnName("DepartmentManagerHrCode");
                entity.Property(e => e.UnitManagerHrCode).HasColumnName("UnitManagerHrCode");
                entity.Property(e => e.SubUnitManagerHrCode).HasColumnName("SubUnitManagerHrCode");
                entity.Property(e => e.TopLevelManagerHrCode).HasColumnName("TopLevelManagerHrCode");
                entity.Property(e => e.AdjustmentPromotionManagerHrCode).HasColumnName("AdjustmentPromotionManagerHrCode");
                entity.Property(e => e.SecondTopLevelManagerHrCode).HasColumnName("SecondTopLevelManagerHrCode");
                entity.Property(e => e.SecondAdjustmentPromotionManagerHrCode).HasColumnName("SecondAdjustmentPromotionManagerHrCode");
                entity.Property(e => e.CompanyName).HasColumnName("CompanyName");


                // --- Relationship Configuration ---
                entity.HasOne(e => e.DepartmentManager).WithMany().HasForeignKey(e => e.DepartmentManagerHrCode).HasPrincipalKey(e => e.HrCode).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.UnitManager).WithMany().HasForeignKey(e => e.UnitManagerHrCode).HasPrincipalKey(e => e.HrCode).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.SubUnitManager).WithMany().HasForeignKey(e => e.SubUnitManagerHrCode).HasPrincipalKey(e => e.HrCode).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.TopLevelManager).WithMany().HasForeignKey(e => e.TopLevelManagerHrCode).HasPrincipalKey(e => e.HrCode).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.AdjustmentPromotionManager).WithMany().HasForeignKey(e => e.AdjustmentPromotionManagerHrCode).HasPrincipalKey(e => e.HrCode).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.SecondTopLevelManager).WithMany().HasForeignKey(e => e.SecondTopLevelManagerHrCode).HasPrincipalKey(e => e.HrCode).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.SecondAdjustmentPromotionManager).WithMany().HasForeignKey(e => e.SecondAdjustmentPromotionManagerHrCode).HasPrincipalKey(e => e.HrCode).OnDelete(DeleteBehavior.Restrict);


            });

            // --- BioData Entity Mapping ---
            modelBuilder.Entity<BioData>(entity =>
            {
                entity.ToTable("BioData");

                entity.Property(e => e.Id).HasColumnName("Id");
                entity.Property(e => e.HrCode).HasColumnName("HrCode");
                entity.Property(e => e.WorkingFromHome).HasColumnName("WorkingFromHome");
                entity.Property(e => e.WorkingFromOffice).HasColumnName("WorkingFromOffice");
                entity.Property(e => e.SickLeave).HasColumnName("SickLeave");
                entity.Property(e => e.AnnualCasualLeave).HasColumnName("AnnualCasualLeave");
                entity.Property(e => e.Other).HasColumnName("Other");

                // --- Relationship Configuration ---
                // Defines a one-to-one relationship with Employee
                entity.HasOne(b => b.Employee)
                      .WithOne() // Assuming no navigation property from Employee back to BioData
                      .HasForeignKey<BioData>(b => b.HrCode)
                      .HasPrincipalKey<Employee>(e => e.HrCode)
                      .OnDelete(DeleteBehavior.Cascade); // If an employee is deleted, their bio data is also deleted.
            });

            // --- PiriorAppresial Entity Mapping ---
            modelBuilder.Entity<PiriorAppresial>(entity =>
            {
                entity.ToTable("PiriorAppresials");

                entity.Property(e => e.Id).HasColumnName("Id");
                entity.Property(e => e.HrCode).HasColumnName("HrCode");
                entity.Property(e => e.FirstYear).HasColumnName("FirstYear");
                entity.Property(e => e.SecondYear).HasColumnName("SecondYear");
                entity.Property(e => e.ThirdYear).HasColumnName("ThirdYear");
                entity.Property(e => e.FourthYear).HasColumnName("FourthYear");
                entity.Property(e => e.FifthYear).HasColumnName("FifthYear");

                // --- Relationship Configuration ---
                // Defines a one-to-one relationship with Employee based on HrCode
                entity.HasOne(p => p.Employee)
                      .WithOne() // Assuming one Employee has one PiriorAppresial record
                      .HasForeignKey<PiriorAppresial>(p => p.HrCode)
                      .HasPrincipalKey<Employee>(e => e.HrCode)
                      .OnDelete(DeleteBehavior.Cascade); // If an employee is deleted, their appraisal data is also deleted.
            });


            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("Users");
                entity.Property(e => e.Id).HasColumnName("Id");
                entity.Property(e => e.HRCode).HasColumnName("HRCode");
                entity.Property(e => e.PasswordHash).HasColumnName("PasswordHash");
                entity.Property(e => e.CreatedDate).HasColumnName("CreatedDate");
                entity.Property(e => e.LastPasswordChangeDate).HasColumnName("LastPasswordChangeDate");

                // === CRITICAL FIX: Apply boolean converter to all boolean properties ===
                entity.Property(e => e.MustChangePassword).HasColumnName("MustChangePassword").HasConversion(boolToIntConverter);
                entity.Property(e => e.IsActive).HasColumnName("IsActive").HasConversion(boolToIntConverter);
                entity.Property(e => e.IsAdmin).HasColumnName("IsAdmin").HasConversion(boolToIntConverter);

                entity.HasOne(u => u.Employee).WithMany().HasForeignKey(u => u.HRCode).HasPrincipalKey(e => e.HrCode).OnDelete(DeleteBehavior.Cascade);
                entity.HasIndex(u => u.HRCode).IsUnique();
                entity.HasMany(u => u.Permissions).WithOne(p => p.User).HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<UserPermission>(entity =>
            {
                entity.ToTable("UserPermissions");
                entity.Property(e => e.Id).HasColumnName("Id");
                entity.Property(e => e.UserId).HasColumnName("UserId");
                entity.Property(e => e.ControllerName).HasColumnName("ControllerName");
            });

            modelBuilder.Entity<Question>(entity =>
            {
                entity.ToTable("Questions");
                entity.Property(e => e.Id).HasColumnName("Id");
                // ... other properties
                entity.Property(q => q.Section).HasDefaultValue("Competency");
                entity.HasIndex(q => q.Tag).HasDatabaseName("IDX_QUESTION_TAG");

                // REMOVED the redundant unique index on DefinitionId. The UNIQUE constraint
                // from the model's data annotation is enough.
                // entity.HasIndex(q => q.DefinitionId).IsUnique().HasDatabaseName("IDX_DEFINITION_ID");
            });
            modelBuilder.Entity<Form>(entity => {
                entity.ToTable("Forms");
                entity.Property(e => e.Id).HasColumnName("Id");
                // ... map other Form properties if needed
                entity.HasOne(f => f.Employee).WithMany().HasForeignKey(f => f.EmployeeHrCode).HasPrincipalKey(e => e.HrCode).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(f => f.Evaluator).WithMany().HasForeignKey(f => f.EvaluationHrCode).HasPrincipalKey(e => e.HrCode).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(f => f.Question).WithMany().HasForeignKey(f => f.DefinitionId).HasPrincipalKey(q => q.DefinitionId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Kpi>(entity => {
                entity.ToTable("Kpis");
                entity.Property(e => e.Id).HasColumnName("Id");
                // ... map other Kpi properties if needed
                entity.Property(k => k.Section).HasDefaultValue("KPI");

                // =====================================================================
                // === FIX: REMOVED REDUNDANT INDEX ====================================
                // The UNIQUE constraint on KpiId (likely from a Data Annotation in Kpi.cs)
                // already creates a unique index. This line was creating a second,
                // conflicting index, causing the ORA-01408 error.
                // entity.HasIndex(k => k.KpiId).IsUnique().HasDatabaseName("IDX_KPI_ID");
                // =====================================================================

                entity.HasIndex(k => k.Tag).HasDatabaseName("IDX_KPI_TAG");
            });

            modelBuilder.Entity<KpiForm>(entity => {
                entity.ToTable("KpiForms");
                entity.Property(e => e.Id).HasColumnName("Id");
                // ... map other KpiForm properties if needed
                entity.HasOne(f => f.Employee).WithMany().HasForeignKey(f => f.EmployeeHrCode).HasPrincipalKey(e => e.HrCode).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(f => f.Evaluator).WithMany().HasForeignKey(f => f.EvaluationHrCode).HasPrincipalKey(e => e.HrCode).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(f => f.Kpi).WithMany().HasForeignKey(f => f.KpiId).HasPrincipalKey(k => k.KpiId).OnDelete(DeleteBehavior.Restrict);
            });

            // =====================================================================
            // === CORRECTED EVALUATION MAPPING ====================================
            // =====================================================================
            modelBuilder.Entity<Evaluation>(entity => {
                entity.ToTable("Evaluations");
                entity.Property(e => e.Id).HasColumnName("Id");

                // Map all other Evaluation properties to their respective column names
                entity.Property(e => e.SubmissionIdentifier).HasColumnName("SubmissionIdentifier");
                entity.Property(e => e.EmployeeHrCode).HasColumnName("EmployeeHrCode");
                entity.Property(e => e.EvaluatorHrCode).HasColumnName("EvaluatorHrCode");
                entity.Property(e => e.EvaluationDate).HasColumnName("EvaluationDate");
                entity.Property(e => e.ItemType).HasColumnName("ItemType");
                entity.Property(e => e.OriginalRecordId).HasColumnName("OriginalRecordId");
                entity.Property(e => e.Rating).HasColumnName("Rating");
                entity.Property(e => e.ActualScore).HasColumnName("ActualScore");
                entity.Property(e => e.Comment).HasColumnName("Comment");
                entity.Property(e => e.IsSubmitted).HasColumnName("IsSubmitted");
                entity.Property(e => e.IsConfirmed).HasColumnName("IsConfirmed");
                entity.Property(e => e.ConfirmationDate).HasColumnName("ConfirmationDate");

                // Add mappings for the new columns الكورسات والترقية
                entity.Property(e => e.RecommendToPromote).HasColumnName("RecommendToPromote");
                entity.Property(e => e.PlansAchieved).HasColumnName("PlansAchieved");
                entity.Property(e => e.PlansImprovement).HasColumnName("PlansImprovement");
                entity.Property(e => e.Recommomendations).HasColumnName("Recommomendations");
                entity.Property(e => e.PromotionJustification).HasColumnName("PromotionJustification");
                //entity.Property(e => e.OtherRecommendations).HasColumnName("CoursesCompleted");
                entity.Property(e => e.SalaryAdjustment).HasColumnName("SalaryAdjustment");

                entity.Property(e => e.SalaryAdjustmentStatus).HasColumnName("SalaryAdjustmentStatus");
                entity.Property(e => e.SalaryAdjustmentDecisionDate).HasColumnName("SalaryAdjustmentDecisionDate");
                entity.Property(e => e.SalaryAdjustmentRejectionReason).HasColumnName("SalaryAdjustmentRejectionReason");
                entity.Property(e => e.SalaryAdjustmentDecisionBy).HasColumnName("SalaryAdjustmentDecisionBy");
                entity.Property(e => e.SalaryAdjustmentApproverHrCode).HasColumnName("SalaryAdjustmentApproverHrCode");

                entity.Property(e => e.CurrentApproverHrCode).HasColumnName("CurrentApproverHrCode");
                entity.Property(e => e.WorkflowStatus).HasColumnName("WorkflowStatus");

                entity.Property(e => e.PromotionStatus).HasColumnName("PromotionStatus");
                entity.Property(e => e.PromotionDecisionDate).HasColumnName("PromotionDecisionDate");
                entity.Property(e => e.PromotionRejectionReason).HasColumnName("PromotionRejectionReason");
                entity.Property(e => e.PromotionDecisionBy).HasColumnName("PromotionDecisionBy");

            });

            modelBuilder.Entity<AdherenceScore>(entity =>
            {
                entity.ToTable("AdherenceScores"); // Explicitly set the table name

                entity.Property(e => e.Id).HasColumnName("Id");
                entity.Property(e => e.EmployeeHrCode).HasColumnName("EmployeeHrCode");
                entity.Property(e => e.Score).HasColumnName("Score");

                // --- Relationship Configuration ---
                // Defines a many-to-one relationship with Employee
                entity.HasOne(a => a.Employee) // Each AdherenceScore has one Employee
                      .WithMany()           // An Employee can have many AdherenceScores
                      .HasForeignKey(a => a.EmployeeHrCode) // The FK in the AdherenceScore table
                      .HasPrincipalKey(e => e.HrCode) // The key it points to in the Employee table
                      .OnDelete(DeleteBehavior.Cascade); // If an employee is deleted, their scores are also deleted.
            });
            // =====================================================================





            // adding here the data for the new module to enter the data by bulk forms to automatic unified bwteen the compatany and the kpi

            // ADD THIS ENTIRE BLOCK
            modelBuilder.Entity<FormAssignment>(entity => {
                entity.ToTable("FormAssignments"); // Sets the database table name
                entity.Property(e => e.Id).HasColumnName("Id");

                // --- Relationship Configuration ---

                // Links FormAssignment.EmployeeHrCode to the Employee table
                entity.HasOne(fa => fa.Employee)
                      .WithMany()
                      .HasForeignKey(fa => fa.EmployeeHrCode)
                      .HasPrincipalKey(e => e.HrCode)
                      .OnDelete(DeleteBehavior.Restrict);

                // Links FormAssignment.EvaluationHrCode to the Employee table
                entity.HasOne(fa => fa.Evaluator)
                      .WithMany()
                      .HasForeignKey(fa => fa.EvaluationHrCode)
                      .HasPrincipalKey(e => e.HrCode)
                      .OnDelete(DeleteBehavior.Restrict);

                // Links FormAssignment.QuestionId to the Questions table's primary key
                entity.HasOne(fa => fa.Question)
                      .WithMany()
                      .HasForeignKey(fa => fa.QuestionId)
                      .HasPrincipalKey(q => q.Id) // Assumes Question's PK is Id
                      .OnDelete(DeleteBehavior.Restrict);

                // Links FormAssignment.KpiId to the Kpis table's primary key
                entity.HasOne(fa => fa.Kpi)
                      .WithMany()
                      .HasForeignKey(fa => fa.KpiId)
                      .HasPrincipalKey(k => k.Id) // Assumes Kpi's PK is Id
                      .OnDelete(DeleteBehavior.Restrict);
            });


            modelBuilder.Entity<SalaryUpload>(entity =>
            {
                entity.ToTable("SalaryUploads");

                entity.Property(e => e.Id).HasColumnName("Id");
                entity.Property(e => e.HrCode).HasColumnName("HrCode");
                entity.Property(e => e.Salary).HasColumnName("Salary").HasColumnType("decimal(18, 2)");
                entity.Property(e => e.Allowance).HasColumnName("Allowance").HasColumnType("decimal(18, 2)");
                entity.Property(e => e.UploadDate).HasColumnName("UploadDate");

                // --- Relationship Configuration ---
                // Defines a many-to-one relationship with Employee
                entity.HasOne(s => s.Employee) // Each SalaryUpload has one Employee
                      .WithMany()           // An Employee can have many SalaryUploads
                      .HasForeignKey(s => s.HrCode) // The FK in the SalaryUpload table
                      .HasPrincipalKey(e => e.HrCode) // The key it points to in the Employee table
                      .OnDelete(DeleteBehavior.Cascade); // If an employee is deleted, their salary uploads are also deleted.
            });

            #endregion

            // =====================================================================
            // === ADDITIONAL ORACLE COMPATIBILITY FIXES ==========================
            // =====================================================================

            // Configure all other entities that might have boolean properties
            // Add explicit boolean conversions for any other entities with boolean fields

            // Example for other entities (uncomment and modify as needed):
            /*
            modelBuilder.Entity<Question>(entity => {
                // If Question has boolean properties, convert them too
                // entity.Property(q => q.IsActive).HasConversion(boolToIntConverter);
            });
            
            modelBuilder.Entity<Form>(entity => {
                // If Form has boolean properties, convert them too
                // entity.Property(f => f.IsCompleted).HasConversion(boolToIntConverter);
            });
            */
        }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            // This globally converts boolean values to 1 (true) and 0 (false) for Oracle compatibility.
            // However, the explicit property configurations above take precedence.
            configurationBuilder.Properties<bool>().HaveConversion<BoolToZeroOneConverter<int>>();
        }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            // Additional Oracle-specific configuration if needed
            if (optionsBuilder.IsConfigured) return;

            // You can add Oracle-specific configurations here if needed
            // optionsBuilder.UseOracle(connectionString, options => {
            //     options.UseOracleSQLCompatibility("11");
            // });
        }
    }
}