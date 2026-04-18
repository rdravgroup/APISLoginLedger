using System;
using System.Collections.Generic;
using DocumentFormat.OpenXml.ExtendedProperties;
using Microsoft.EntityFrameworkCore;
using store_app_apis.Modal;
using store_app_apis.Models;
using store_app_apis.Repos.Models;
namespace store_app_apis.Repos;

public partial class StoreAppContext : DbContext
{

    public StoreAppContext()
    {
    }
    public StoreAppContext(DbContextOptions<StoreAppContext> options)
        : base(options)
    {
    }

    public DbSet<UniqueKeyTracker> UniqueKeyTrackers { get; set; } // ✅ Register the entity
    public DbSet<UniqueKeyTracker> TblUniqueKeyGenerators { get; set; } // ✅ Alias for company service
    public virtual DbSet<TblCompanyImproved> TblCompaniesImproved { get; set; } = null!;  // Single source of truth for company data
    public virtual DbSet<TblCompanyDeclaration> TblCompanyDeclarations { get; set; }
    public virtual DbSet<TblCustomer> TblCustomers { get; set; }
    public virtual DbSet<TblMenu> TblMenus { get; set; }
    public virtual DbSet<TblOtpManager> TblOtpManagers { get; set; }
    public virtual DbSet<TblProductimage> TblProductimages { get; set; }
    public virtual DbSet<TblPwdManger> TblPwdMangers { get; set; }
    public virtual DbSet<TblRefreshtoken> TblRefreshtokens { get; set; }
    public virtual DbSet<TblRole> TblRoles { get; set; }
    public virtual DbSet<TblRolepermission> TblRolepermissions { get; set; }
    public virtual DbSet<TblTempuser> TblTempusers { get; set; }
    public virtual DbSet<TblUser> TblUsers { get; set; }
    public virtual DbSet<TblLoginLog> TblLoginLogs { get; set; } = null!;  // ✅ Login history tracking

    /// <summary>
    /// </summary>
    public virtual DbSet<TblCategory> TblCategories { get; set; } = null!;
    public virtual DbSet<TblMeasurement> TblMeasurements { get; set; } = null!;
    public virtual DbSet<TblCountry> TblCountries { get; set; } = null!;
    public virtual DbSet<TblState> TblStates { get; set; } = null!;


    //public virtual DbSet<TblSalesHeader> TblSalesHeaders { get; set; } = null!;
    //public virtual DbSet<TblSalesProductInfo> TblSalesProductInfos { get; set; } = null!;

    public virtual DbSet<TblDesignation> TblDesignations { get; set; }
    public virtual DbSet<TblEmployee> TblEmployees { get; set; }
    public virtual DbSet<TblInvoiceHeader> TblInvoicesHeaders { get; set; }
    public virtual DbSet<TblQuickInvoice> TblQuickInvoices { get; set; }
    public virtual DbSet<TblSalesProductinfo> TblSalesProductinfo_S { get; set; }
    // public virtual DbSet<SalesProductInfoDTONM> SalesProductInfoDTONM_S { get; set; }

    // ✅ Customer Ledger Module (Accounts Receivable)
    public virtual DbSet<TblCustomerLedger> TblCustomerLedgers { get; set; }
    public virtual DbSet<TblCustomerOutstanding> TblCustomerOutstandings { get; set; }
    public virtual DbSet<TblCustomerPayment> TblCustomerPayments { get; set; }
    public virtual DbSet<TblPaymentAllocation> TblPaymentAllocations { get; set; }
    public virtual DbSet<TblAgeingSnapshot> TblAgeingSnapshots { get; set; }








    public virtual DbSet<TblProduct> TblProducts { get; set; } = null!;

    // Stay-updated subscribers
    public virtual DbSet<TblStayUpdated> TblStayUpdateds { get; set; }
    // Broadcast records and metrics
    public virtual DbSet<TblBroadcast> TblBroadcasts { get; set; }
    // Contact us and service of interest
    public virtual DbSet<store_app_apis.Repos.Models.TblContactUs> TblContactUs { get; set; }
    public virtual DbSet<store_app_apis.Repos.Models.TblServiceOfInterest> TblServiceOfInterests { get; set; }




    /// <param name="modelBuilder"></param>
    //    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    //#warning To protect potentially sensitive information in your connection string, you should move it out of source code. You can avoid scaffolding the connection string by using the Name= syntax to read it from configuration - see https://go.microsoft.com/fwlink/?linkid=2131148. For more guidance on storing connection strings, see https://go.microsoft.com/fwlink/?LinkId=723263.
    //        => optionsBuilder.UseSqlServer("Server=tcp:SANJU\\MSSQLSERVER_2022;Initial Catalog=test_db;Persist Security Info=True;User ID=sa;Password=Di@251521;TrustServerCertificate=True;");
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UniqueKeyTracker>().ToTable("UniqueKeyTracker"); // ✅ Map to table
        modelBuilder.Entity<UniqueKeyTracker>().HasKey(t => t.Prefix); // ✅ Define primary key

        // Configure improved company model
        modelBuilder.Entity<TblCompanyImproved>()
            .ToTable("tbl_company")
            .HasKey(c => c.CompanyId);

        modelBuilder.Entity<TblCompanyImproved>()
            .Property(c => c.CompanyId)
            .HasMaxLength(20)
            .IsUnicode(false)
            .IsRequired();

        modelBuilder.Entity<TblCompanyImproved>()
            .HasIndex(c => c.CompanyId)
            .IsUnique();

        modelBuilder.Entity<TblCompanyImproved>()
            .HasIndex(c => c.EmailId)
            .IsUnique();

        modelBuilder.Entity<TblCompanyImproved>()
            .HasIndex(c => c.GstNumber)
            .IsUnique();

        modelBuilder.Entity<TblCompanyImproved>()
            .HasIndex(c => c.Status);

        modelBuilder.Entity<TblCompanyImproved>()
            .Property(c => c.CreatedDate)
            .HasColumnType("datetime")
            .HasDefaultValueSql("(getdate())");

        modelBuilder.Entity<TblCompanyImproved>()
            .Property(c => c.UpdatedDate)
            .HasColumnType("datetime")
            .HasDefaultValueSql("(getdate())");

        modelBuilder.Entity<TblCompanyImproved>()
            .Property(c => c.UniqueKeyID)
            .HasComputedColumnSql("'COMP'+CONVERT([nvarchar](20),[Rec_Id])")
            .ValueGeneratedOnAddOrUpdate();

          // Company declaration mapping
          modelBuilder.Entity<TblCompanyDeclaration>(entity =>
          {
            entity.ToTable("tbl_company_declaration");
            entity.HasKey(e => e.Rec_Id);

            entity.Property(e => e.Rec_Id)
                .HasColumnName("Rec_Id")
                .ValueGeneratedOnAdd();

            entity.Property(e => e.CompanyId)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasColumnName("CompanyId");

            entity.Property(e => e.Declaration)
                .HasMaxLength(500)
                .HasColumnName("Declaration");

            entity.Property(e => e.Active)
                .HasMaxLength(5)
                .IsUnicode(false)
                .HasColumnName("Active");

            entity.Property(e => e.CreatedDate)
                .HasColumnName("create_date")
                .HasColumnType("datetime")
                .HasDefaultValueSql("(getdate())");

            entity.Property(e => e.UpdatedDate)
                .HasColumnName("update_date")
                .HasColumnType("datetime");

            entity.Property(e => e.CreateIp)
                .HasMaxLength(20)
                .HasColumnName("create_ip");

            entity.Property(e => e.UpdateIp)
                .HasMaxLength(20)
                .HasColumnName("update_ip");
          });


        modelBuilder.Entity<TblProduct>(entity =>
        {
            entity.HasKey(e => e.UniqueKeyID).HasName("PK_Tbl_product");

            entity.Property(e => e.RecId)
                  .UseIdentityColumn(1001, 1); // Matches IDENTITY(1001,1) in SQL

            entity.Property(e => e.ProductName).HasMaxLength(200);
            entity.Property(e => e.Measurement).HasMaxLength(10).IsUnicode(false);
            entity.Property(e => e.HsnSacNumber).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.CategoryCode).HasMaxLength(20).IsUnicode(false);

            entity.Property(e => e.TotalGstRate).HasColumnType("numeric(18, 3)");
            entity.Property(e => e.CgstRate).HasColumnType("numeric(18, 3)");
            entity.Property(e => e.ScgstRate).HasColumnType("numeric(18, 3)");
            entity.Property(e => e.RateWithoutTax).HasColumnType("numeric(18, 3)");
            entity.Property(e => e.RateWithTax).HasColumnType("numeric(18, 3)");
            // Purchase rate fields
            entity.Property(e => e.PurchaseRate).HasColumnType("numeric(18, 3)");
            entity.Property(e => e.PurchaseRateDate).HasColumnType("datetime");

            entity.Property(e => e.CreateDate)
                  .HasDefaultValueSql("(getdate())")
                  .HasColumnType("datetime");

            entity.Property(e => e.UpdateDate).HasColumnType("datetime");
            entity.Property(e => e.CreateIp).HasMaxLength(20);
            entity.Property(e => e.UpdateIp).HasMaxLength(20);
            entity.Property(e => e.Remark).HasMaxLength(200);
            entity.Property(e => e.IsActive);

            entity.ToTable("Tbl_product");
        });







        modelBuilder.Entity<TblCustomer>().ToTable("tbl_customer");
        modelBuilder.Entity<TblCustomer>().HasKey(c => c.UniqueKeyID);
        modelBuilder.Entity<TblCustomer>().HasIndex(c => c.UniqueKeyID).IsUnique();
        modelBuilder.Entity<TblCustomer>().Property(e => e.UniqueKeyID).ValueGeneratedOnAdd();
        modelBuilder.Entity<TblCustomer>().Property(e => e.Rec_Id).ValueGeneratedOnAdd();
        // NOTE: CustomerDTO is a DTO, not a database entity - do not configure it as an entity
        // Use TblCustomer instead for any customer data access




        modelBuilder.Entity<TblInvoiceHeader>(entity =>
        {
            entity.HasKey(e => new { e.InvoiceYear, e.InvoiceNumber }).HasName("PK_Tbl_Invoice");

            entity.ToTable("tbl_Invoice");

            entity.Property(e => e.InvoiceYear)
                .HasMaxLength(4)
                .IsUnicode(false)
                .HasColumnName("invoice_year");
            entity.Property(e => e.InvoiceNumber)
                .HasMaxLength(20)
                .HasColumnName("invoice_number");
            entity.Property(e => e.CompanyId)
                .HasMaxLength(10)
                .HasColumnName("company_id");
            entity.Property(e => e.CreateBy)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasColumnName("create_by");
            entity.Property(e => e.CreateDate)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime")
                .HasColumnName("create_date");
            entity.Property(e => e.CreateIp)
                .HasMaxLength(20)
                .HasColumnName("create_ip");
            entity.Property(e => e.CustomerId)
                .HasMaxLength(20)
                .HasColumnName("customer_id");
            entity.Property(e => e.DeliveryNote)
                .HasMaxLength(200)
                .HasColumnName("delivery_note");
            entity.Property(e => e.Destination)
                .HasMaxLength(200)
                .HasColumnName("destination");
            entity.Property(e => e.DispatchedThrough)
                .HasMaxLength(200)
                .HasColumnName("dispatched_through");
            entity.Property(e => e.InvoiceDate)
                .HasColumnType("datetime")
                .HasColumnName("invoice_date");
            entity.Property(e => e.RecId)
                .ValueGeneratedOnAdd()
                .HasColumnName("Rec_Id");
            entity.Property(e => e.Remark)
                .HasMaxLength(20)
                .HasColumnName("remark");
            entity.Property(e => e.TotalAmount)
                .HasColumnType("numeric(18, 2)")
                .HasColumnName("totalamount");
            entity.Property(e => e.UpdateBy)
                .HasMaxLength(20)
                .IsUnicode(false)
                .HasColumnName("update_by");
            entity.Property(e => e.UpdateDate)
                .HasColumnType("datetime")
                .HasColumnName("update_date");
            entity.Property(e => e.UpdateIp)
                .HasMaxLength(20)
                .HasColumnName("update_ip");

            // Configure foreign key relationships
            entity.HasOne(i => i.Company)
                .WithMany()
                .HasForeignKey(i => i.CompanyId)
                .HasPrincipalKey(c => c.CompanyId)  // Explicitly map to CompanyId in CompanyDTONM
                .OnDelete(DeleteBehavior.SetNull);  // Changed to SetNull to avoid cascade delete issues

            entity.HasOne(i => i.Customer)
                .WithMany()
                .HasForeignKey(i => i.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.HasSequence("Rec_ID").StartsAt(1000L);
        // Service of Interest mapping
        modelBuilder.Entity<store_app_apis.Repos.Models.TblServiceOfInterest>(entity =>
        {
            entity.ToTable("tbl_service_of_interest");
            entity.HasKey(e => e.Rec_Id);
            entity.Property(e => e.Rec_Id).HasColumnName("Rec_Id").ValueGeneratedOnAdd();
            entity.Property(e => e.Name).HasColumnName("Name").HasMaxLength(200);
            entity.Property(e => e.Description).HasColumnName("Description").HasMaxLength(1000);
            entity.Property(e => e.Active).HasColumnName("Active").HasMaxLength(5).IsUnicode(false);
            entity.Property(e => e.CreatedDate).HasColumnName("create_date").HasColumnType("datetime").HasDefaultValueSql("(getdate())");
            entity.Property(e => e.UpdatedDate).HasColumnName("update_date").HasColumnType("datetime");
            entity.Property(e => e.CreateIp).HasColumnName("create_ip").HasMaxLength(20);
            entity.Property(e => e.UpdateIp).HasColumnName("update_ip").HasMaxLength(20);
        });

        // Contact us mapping
        modelBuilder.Entity<store_app_apis.Repos.Models.TblContactUs>(entity =>
        {
            entity.ToTable("tbl_contact_us");
            entity.HasKey(e => e.Rec_Id);
            entity.Property(e => e.Rec_Id).HasColumnName("Rec_Id").ValueGeneratedOnAdd();
            entity.Property(e => e.FullName).HasColumnName("FullName").HasMaxLength(50);
            entity.Property(e => e.Email).HasColumnName("Email").HasMaxLength(33).IsUnicode(false);
            entity.Property(e => e.CountryCode).HasColumnName("CountryCode").HasMaxLength(6).IsUnicode(false);
            entity.Property(e => e.PhoneNumber).HasColumnName("PhoneNumber").HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.ServiceId).HasColumnName("ServiceId");
            entity.Property(e => e.Message).HasColumnName("Message").HasMaxLength(2000);
            entity.Property(e => e.Replied).HasColumnName("Replied").HasMaxLength(5).IsUnicode(false);
            entity.Property(e => e.ReplyMessage).HasColumnName("ReplyMessage").HasMaxLength(2000);
            entity.Property(e => e.ReplyDate).HasColumnName("ReplyDate").HasColumnType("datetime");
            entity.Property(e => e.CreatedDate).HasColumnName("create_date").HasColumnType("datetime").HasDefaultValueSql("(getdate())");
            entity.Property(e => e.CreateIp).HasColumnName("create_ip").HasMaxLength(20);

            // Foreign key to ServiceOfInterest (optional)
            entity.HasOne<store_app_apis.Repos.Models.TblServiceOfInterest>()
                  .WithMany()
                  .HasForeignKey(e => e.ServiceId)
                  .OnDelete(DeleteBehavior.SetNull);
        });
        /// aaded 25/10/2025
        modelBuilder.Entity<TblSalesProductinfo>(entity =>
        {
            entity.ToTable("tbl_sales_productinfo");

            entity.HasKey(e => new { e.InvoiceYear, e.InvoiceNumber, e.ProductId })
                  .HasName("PK_tbl_SalesInvoiceDetail");

            entity.Property(e => e.RecId).HasColumnName("Rec_ID").ValueGeneratedOnAdd();

            entity.HasOne(sp => sp.InvoiceHeader)
                  .WithMany(h => h.SalesItems)
                  .HasForeignKey(sp => new { sp.InvoiceYear, sp.InvoiceNumber })
                  .HasPrincipalKey(h => new { h.InvoiceYear, h.InvoiceNumber });

            entity.HasOne(sp => sp.Product)
                  .WithMany()
                  .HasForeignKey(sp => sp.ProductId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

       
        modelBuilder.Entity<TblCategory>().ToTable("tbl_Category");
        modelBuilder.Entity<TblCategory>().HasKey(c => c.UniqueKeyID);
        modelBuilder.Entity<TblCategory>().HasIndex(c => c.UniqueKeyID).IsUnique();
        modelBuilder.Entity<TblCategory>().Property(e => e.UniqueKeyID).ValueGeneratedOnAdd();
        modelBuilder.Entity<TblCategory>().Property(e => e.Rec_Id).ValueGeneratedOnAdd();

        modelBuilder.Entity<TblMeasurement>().ToTable("tbl_Measurement");
        modelBuilder.Entity<TblMeasurement>().HasKey(c => c.UniqueKeyID);
        modelBuilder.Entity<TblMeasurement>().HasIndex(c => c.UniqueKeyID).IsUnique();
        modelBuilder.Entity<TblMeasurement>().Property(e => e.UniqueKeyID).ValueGeneratedOnAdd();
        modelBuilder.Entity<TblMeasurement>().Property(e => e.Rec_Id).ValueGeneratedOnAdd();

        modelBuilder.Entity<TblCountry>().ToTable("tbl_country");
        modelBuilder.Entity<TblCountry>().HasKey(c => c.CountryCode);

        modelBuilder.Entity<TblState>().ToTable("tbl_state");
        modelBuilder.Entity<TblState>().HasKey(s => s.StateCode);

        // TblUser entity configuration
        modelBuilder.Entity<TblUser>(entity =>
        {
            // Use Email as the primary key to match the database schema
            entity.HasKey(e => e.Email).HasName("PK_tbl_user");
            entity.ToTable("tbl_user");

            // Configure column mappings to match SQL schema
            entity.Property(e => e.Username)
                .HasColumnName("username")
                .HasMaxLength(50)
                .IsUnicode(false)
                .IsRequired(false);

            entity.Property(e => e.Name)
                .HasColumnName("name")
                .HasMaxLength(250)
                .IsUnicode(false)
                .IsRequired();

            entity.Property(e => e.Email)
                .HasColumnName("email")
                .HasMaxLength(100)
                .IsUnicode(false);

            entity.Property(e => e.Phone)
                .HasColumnName("phone")
                .HasMaxLength(20)
                .IsUnicode(false);

            entity.Property(e => e.Password)
                .HasColumnName("password")
                .HasMaxLength(50)
                .IsUnicode(false);

            entity.Property(e => e.Isactive)
                .HasColumnName("isactive");

            entity.Property(e => e.Role)
                .HasColumnName("role")
                .HasMaxLength(50)
                .IsUnicode(false);

            entity.Property(e => e.Islocked)
                .HasColumnName("islocked");

            entity.Property(e => e.Failattempt)
                .HasColumnName("failattempt");

            entity.Property(e => e.GoogleId)
                .HasColumnName("google_id")
                .HasMaxLength(100)
                .IsUnicode(false);

            entity.Property(e => e.PasswordHash)
                .HasColumnName("PasswordHash")
                .IsUnicode(false);

            entity.Property(e => e.AuthProvider)
                .HasColumnName("AuthProvider")
                .HasMaxLength(50)
                .IsUnicode(false);

            entity.Property(e => e.CreatedAt)
                .HasColumnName("CreatedAt")
                .HasColumnType("datetime2");

            entity.Property(e => e.UpdatedAt)
                .HasColumnName("UpdatedAt")
                .HasColumnType("datetime2");

            // Configure default values
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("getutcdate()");

            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("getutcdate()");

            entity.Property(e => e.AuthProvider)
                .HasDefaultValue("EmailPassword");
        });

        // Quick Invoice configuration
        modelBuilder.Entity<TblQuickInvoice>(entity =>
        {
            entity.ToTable("tbl_quickinvoice");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.QuickInvoiceNumber).HasMaxLength(50).IsRequired();
            entity.HasIndex(e => e.QuickInvoiceNumber).IsUnique();
            entity.Property(e => e.ItemsJson).HasColumnType("nvarchar(max)");
            entity.Property(e => e.GrandTotal).HasColumnType("numeric(18,2)");
            entity.Property(e => e.CreatedAt).HasColumnType("datetime").HasDefaultValueSql("(getdate())");
            entity.Property(e => e.CompanyId).HasColumnName("companyid").HasMaxLength(50).IsUnicode(false).IsRequired(false);
        });

        // ✅ Customer Ledger Module Configuration
        // TblCustomerLedger - Main ledger entries
        modelBuilder.Entity<TblCustomerLedger>(entity =>
        {
            entity.ToTable("tbl_customer_ledger");
            entity.HasKey(e => e.LedgerId);
            
            entity.Property(e => e.CompanyId).HasMaxLength(10).IsUnicode(false).IsRequired();
            entity.Property(e => e.CustomerId).HasMaxLength(20).IsRequired();
            entity.Property(e => e.ReferenceType).HasMaxLength(20).IsUnicode(false).IsRequired();
            entity.Property(e => e.ReferenceNumber).HasMaxLength(50).IsRequired();
            entity.Property(e => e.DebitAmount).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.CreditAmount).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.OutstandingAmount).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.AgeingBucket).HasMaxLength(10).IsUnicode(false).HasDefaultValue("0-30");
            entity.Property(e => e.Description).HasMaxLength(255).IsUnicode(false);
            entity.Property(e => e.CreateDate).HasColumnType("datetime").HasDefaultValueSql("(getutcdate())");
            entity.Property(e => e.UpdateDate).HasColumnType("datetime");
            entity.Property(e => e.CreateBy).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.UpdateBy).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.CreateIp).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.UpdateIp).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            
            entity.HasIndex(e => new { e.CompanyId, e.CustomerId });
            entity.HasIndex(e => new { e.ReferenceType, e.ReferenceNumber });
            entity.HasIndex(e => e.AgeingBucket);
            
            entity.HasOne(l => l.Customer)
                .WithMany()
                .HasForeignKey(l => l.CustomerId)
                .HasPrincipalKey(c => c.UniqueKeyID)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // TblCustomerOutstanding - Summary table for fast queries
        modelBuilder.Entity<TblCustomerOutstanding>(entity =>
        {
            entity.ToTable("tbl_customer_outstanding");
            entity.HasKey(e => e.OutstandingId);
            
            entity.Property(e => e.CompanyId).HasMaxLength(10).IsUnicode(false).IsRequired();
            entity.Property(e => e.CustomerId).HasMaxLength(20).IsRequired();
            entity.Property(e => e.TotalInvoiced).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.TotalPaid).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.OutstandingAmount).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.Current_0_30).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.Overdue_31_60).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.Overdue_61_90).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.Overdue_90Plus).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.HighestOutstanding).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.UpdateDate).HasColumnType("datetime").HasDefaultValueSql("(getutcdate())");
            
            entity.HasIndex(e => new { e.CompanyId, e.CustomerId }).IsUnique();
            entity.HasIndex(e => e.OutstandingAmount);
            
            entity.HasOne(o => o.Customer)
                .WithMany()
                .HasForeignKey(o => o.CustomerId)
                .HasPrincipalKey(c => c.UniqueKeyID)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // TblCustomerPayment - Payment receipts
        modelBuilder.Entity<TblCustomerPayment>(entity =>
        {
            entity.ToTable("tbl_customer_payment");
            entity.HasKey(e => e.PaymentId);
            
            entity.Property(e => e.CompanyId).HasMaxLength(10).IsUnicode(false).IsRequired();
            entity.Property(e => e.CustomerId).HasMaxLength(20).IsRequired();
            entity.Property(e => e.PaymentNumber).HasMaxLength(50).IsRequired();
            entity.Property(e => e.PaymentAmount).HasColumnType("numeric(18,2)").IsRequired();
            entity.Property(e => e.PaymentMethod).HasMaxLength(20).IsUnicode(false).HasDefaultValue("BANK_TRANSFER");
            entity.Property(e => e.ChequeNumber).HasMaxLength(50);
            entity.Property(e => e.ChequeBank).HasMaxLength(100);
            entity.Property(e => e.ChequeBranch).HasMaxLength(100);
            entity.Property(e => e.AllocatedAmount).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.UnallocatedAmount).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.Status).HasMaxLength(20).IsUnicode(false).HasDefaultValue("PENDING");
            entity.Property(e => e.Notes).HasMaxLength(255);
            entity.Property(e => e.CreateDate).HasColumnType("datetime").HasDefaultValueSql("(getutcdate())");
            entity.Property(e => e.UpdateDate).HasColumnType("datetime");
            entity.Property(e => e.CreateBy).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.UpdateBy).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.CreateIp).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.UpdateIp).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.IsActive).HasDefaultValue(true);
            
            entity.HasIndex(e => new { e.CompanyId, e.CustomerId });
            entity.HasIndex(e => e.PaymentNumber).IsUnique();
            entity.HasIndex(e => e.Status);
            
            entity.HasOne(p => p.Customer)
                .WithMany()
                .HasForeignKey(p => p.CustomerId)
                .HasPrincipalKey(c => c.UniqueKeyID)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // TblPaymentAllocation - Invoice-to-Payment mapping
        modelBuilder.Entity<TblPaymentAllocation>(entity =>
        {
            entity.ToTable("tbl_payment_allocation");
            entity.HasKey(e => e.AllocationId);
            
            entity.Property(e => e.CompanyId).HasMaxLength(10).IsUnicode(false).IsRequired();
            entity.Property(e => e.CustomerId).HasMaxLength(20).IsRequired();
            entity.Property(e => e.PaymentNumber).HasMaxLength(50).IsRequired();
            entity.Property(e => e.InvoiceNumber).HasMaxLength(50).IsRequired();
            entity.Property(e => e.AllocatedAmount).HasColumnType("numeric(18,2)").IsRequired();
            entity.Property(e => e.AllocationNotes).HasMaxLength(255);
            entity.Property(e => e.CreateDate).HasColumnType("datetime").HasDefaultValueSql("(getutcdate())");
            entity.Property(e => e.CreateBy).HasMaxLength(20).IsUnicode(false);
            entity.Property(e => e.CreateIp).HasMaxLength(20).IsUnicode(false);
            
            entity.HasIndex(e => new { e.CompanyId, e.PaymentNumber });
            entity.HasIndex(e => new { e.CompanyId, e.InvoiceNumber });
        });

        // TblAgeingSnapshot - Historical ageing data
        modelBuilder.Entity<TblAgeingSnapshot>(entity =>
        {
            entity.ToTable("tbl_ageing_snapshot");
            entity.HasKey(e => e.SnapshotId);
            
            entity.Property(e => e.CompanyId).HasMaxLength(10).IsUnicode(false).IsRequired();
            entity.Property(e => e.CustomerId).HasMaxLength(20).IsRequired();
            entity.Property(e => e.SnapshotDate).HasColumnType("datetime").HasDefaultValueSql("(getutcdate())");
            entity.Property(e => e.TotalCurrent_0_30).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.TotalOverdue_31_60).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.TotalOverdue_61_90).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.TotalOverdue_90Plus).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.GrandTotal).HasColumnType("numeric(18,2)").HasDefaultValue(0);
            entity.Property(e => e.CreatedBy).HasMaxLength(20).IsUnicode(false);
            
            entity.HasIndex(e => new { e.CompanyId, e.CustomerId });
            entity.HasIndex(e => e.SnapshotDate);
        });

        // Stay-updated subscribers
        modelBuilder.Entity<TblStayUpdated>(entity =>
        {
            entity.ToTable("tbl_stayupdated");
            entity.HasKey(e => e.Rec_Id);
            entity.Property(e => e.Rec_Id).HasColumnName("Rec_Id").ValueGeneratedOnAdd();
            entity.Property(e => e.Email).HasColumnName("email").HasMaxLength(100).IsUnicode(false).IsRequired();
            entity.Property(e => e.CreateDate).HasColumnName("create_date").HasColumnType("datetime").HasDefaultValueSql("(getdate())");
                entity.Property(e => e.CreateIp).HasColumnName("create_ip").HasMaxLength(50).IsUnicode(false);
                entity.Property(e => e.FirstName).HasColumnName("first_name").HasMaxLength(150).IsUnicode(false).IsRequired(false);
            entity.HasIndex(e => e.Email).IsUnique();
        });

        // Broadcasts: store send metrics and errors
        modelBuilder.Entity<TblBroadcast>(entity =>
        {
            entity.ToTable("tbl_broadcast");
            entity.HasKey(e => e.Rec_Id);
            entity.Property(e => e.Rec_Id).HasColumnName("Rec_Id").ValueGeneratedOnAdd();
            entity.Property(e => e.Subject).HasColumnName("subject").HasMaxLength(200).IsUnicode(false).IsRequired();
            entity.Property(e => e.Body).HasColumnName("body").HasColumnType("nvarchar(max)");
            entity.Property(e => e.CreatedDate).HasColumnName("created_date").HasColumnType("datetime").HasDefaultValueSql("(getdate())");
            entity.Property(e => e.CreatedBy).HasColumnName("created_by").HasMaxLength(100).IsUnicode(false);
            entity.Property(e => e.TotalRecipients).HasColumnName("total_recipients");
            entity.Property(e => e.SuccessCount).HasColumnName("success_count");
            entity.Property(e => e.FailureCount).HasColumnName("failure_count");
            entity.Property(e => e.DurationMs).HasColumnName("duration_ms");
            entity.Property(e => e.ErrorSummary).HasColumnName("error_summary").HasMaxLength(2000).IsUnicode(false);
            entity.HasIndex(e => e.CreatedDate);
        });

        OnModelCreatingPartial(modelBuilder);
    }
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
