using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace store_app_apis.Repos.Models
{
    [Table("tbl_vendor")]
    [PrimaryKey(nameof(VendorId), nameof(CompanyId))]
    public class TblVendor
    {
        [Column("vendor_id")][MaxLength(20)]   public string  VendorId      { get; set; } = null!;
        [Column("company_id")][MaxLength(20)]  public string  CompanyId     { get; set; } = null!;
        [Column("vendor_name")][MaxLength(200)]public string  VendorName    { get; set; } = null!;
        [Column("contact_person")][MaxLength(100)] public string? ContactPerson { get; set; }
        [Column("email")][MaxLength(200)]      public string? Email         { get; set; }
        [Column("phone")][MaxLength(20)]       public string? Phone         { get; set; }
        [Column("mobile")][MaxLength(20)]      public string? Mobile        { get; set; }
        [Column("address")][MaxLength(500)]    public string? Address       { get; set; }
        [Column("city")][MaxLength(100)]       public string? City          { get; set; }
        [Column("state_name")][MaxLength(100)] public string? StateName     { get; set; }
        [Column("state_code")][MaxLength(10)]  public string? StateCode     { get; set; }
        [Column("country_name")][MaxLength(100)] public string? CountryName { get; set; }
        [Column("pincode")][MaxLength(10)]     public string? Pincode       { get; set; }
        [Column("gstin")][MaxLength(20)]       public string? Gstin         { get; set; }
        [Column("pan")][MaxLength(15)]         public string? Pan           { get; set; }
        [Column("payment_terms_days")]         public int     PaymentTermsDays { get; set; } = 30;
        [Column("bank_name")][MaxLength(100)]  public string? BankName      { get; set; }
        [Column("bank_account_no")][MaxLength(30)] public string? BankAccountNo { get; set; }
        [Column("bank_ifsc")][MaxLength(15)]   public string? BankIfsc      { get; set; }
        [Column("opening_balance")][Precision(18,2)] public decimal OpeningBalance { get; set; }
        [Column("credit_limit")][Precision(18,2)]    public decimal CreditLimit    { get; set; }
        [Column("rating")]                     public byte    Rating        { get; set; } = 3;
        [Column("is_active")]                  public bool    IsActive      { get; set; } = true;
        [Column("notes")][MaxLength(500)]      public string? Notes         { get; set; }
        [Column("create_by")][MaxLength(100)]  public string? CreateBy      { get; set; }
        [Column("create_date")]                public DateTime CreateDate   { get; set; }
        [Column("create_ip")][MaxLength(45)]   public string? CreateIp      { get; set; }
        [Column("update_by")][MaxLength(100)]  public string? UpdateBy      { get; set; }
        [Column("update_date")]                public DateTime? UpdateDate  { get; set; }
        [Column("update_ip")][MaxLength(45)]   public string? UpdateIp      { get; set; }
    }

    [Table("tbl_vendor_rating")]
    public class TblVendorRating
    {
        [Key][Column("rating_id")]             public long    RatingId      { get; set; }
        [Column("company_id")][MaxLength(20)]  public string  CompanyId     { get; set; } = null!;
        [Column("vendor_id")][MaxLength(20)]   public string  VendorId      { get; set; } = null!;
        [Column("rating")]                     public byte    Rating        { get; set; }
        [Column("quality_score")]              public byte?   QualityScore  { get; set; }
        [Column("delivery_score")]             public byte?   DeliveryScore { get; set; }
        [Column("price_score")]                public byte?   PriceScore    { get; set; }
        [Column("comments")][MaxLength(500)]   public string? Comments      { get; set; }
        [Column("rated_by")][MaxLength(100)]   public string? RatedBy       { get; set; }
        [Column("rated_date")]                 public DateTime RatedDate    { get; set; }
    }

    [Table("tbl_purchase_order")]
    [PrimaryKey(nameof(PoNumber))]
    public class TblPurchaseOrder
    {
        [Column("po_number")][MaxLength(30)]   public string  PoNumber      { get; set; } = null!;
        [Column("company_id")][MaxLength(20)]  public string  CompanyId     { get; set; } = null!;
        [Column("vendor_id")][MaxLength(20)]   public string  VendorId      { get; set; } = null!;
        [Column("po_date")]                    public DateTime PoDate       { get; set; }
        [Column("expected_date")]              public DateTime? ExpectedDate { get; set; }
        [Column("status")][MaxLength(20)]      public string  Status        { get; set; } = "draft";
        [Column("reference_no")][MaxLength(50)] public string? ReferenceNo  { get; set; }
        [Column("delivery_address")][MaxLength(500)] public string? DeliveryAddress { get; set; }
        [Column("payment_terms")][MaxLength(100)] public string? PaymentTerms { get; set; }
        [Column("shipping_terms")][MaxLength(100)] public string? ShippingTerms { get; set; }
        [Column("freight_charges")][Precision(18,2)] public decimal FreightCharges { get; set; }
        [Column("other_charges")][Precision(18,2)]   public decimal OtherCharges   { get; set; }
        [Column("discount_amount")][Precision(18,2)] public decimal DiscountAmount { get; set; }
        [Column("subtotal")][Precision(18,2)]        public decimal Subtotal       { get; set; }
        [Column("cgst_amount")][Precision(18,2)]     public decimal CgstAmount     { get; set; }
        [Column("sgst_amount")][Precision(18,2)]     public decimal SgstAmount     { get; set; }
        [Column("igst_amount")][Precision(18,2)]     public decimal IgstAmount     { get; set; }
        [Column("total_gst_amount")][Precision(18,2)] public decimal TotalGstAmount { get; set; }
        [Column("grand_total")][Precision(18,2)]     public decimal GrandTotal      { get; set; }
        [Column("amount_in_words")][MaxLength(500)]  public string? AmountInWords   { get; set; }
        [Column("remark")][MaxLength(500)]           public string? Remark          { get; set; }
        [Column("approved_by")][MaxLength(100)]      public string? ApprovedBy      { get; set; }
        [Column("approved_date")]                    public DateTime? ApprovedDate  { get; set; }
        [Column("create_by")][MaxLength(100)]        public string? CreateBy        { get; set; }
        [Column("create_date")]                      public DateTime CreateDate     { get; set; }
        [Column("create_ip")][MaxLength(45)]         public string? CreateIp        { get; set; }
        [Column("update_by")][MaxLength(100)]        public string? UpdateBy        { get; set; }
        [Column("update_date")]                      public DateTime? UpdateDate    { get; set; }
        [Column("update_ip")][MaxLength(45)]         public string? UpdateIp        { get; set; }
        public ICollection<TblPurchaseOrderItem> Items { get; set; } = new List<TblPurchaseOrderItem>();
    }

    [Table("tbl_purchase_order_item")]
    public class TblPurchaseOrderItem
    {
        [Key][Column("rec_id")]                public long    RecId        { get; set; }
        [Column("po_number")][MaxLength(30)]   public string  PoNumber     { get; set; } = null!;
        [Column("product_id")][MaxLength(50)]  public string  ProductId    { get; set; } = null!;
        [Column("product_name")][MaxLength(300)] public string? ProductName { get; set; }
        [Column("hsn_sac")][MaxLength(20)]     public string? HsnSac       { get; set; }
        [Column("measurement")][MaxLength(30)] public string? Measurement  { get; set; }
        [Column("ordered_qty")][Precision(18,3)]  public decimal OrderedQty   { get; set; }
        [Column("received_qty")][Precision(18,3)] public decimal ReceivedQty  { get; set; }
        [Column("rate")][Precision(18,4)]         public decimal Rate          { get; set; }
        [Column("discount_pct")][Precision(5,2)]  public decimal DiscountPct  { get; set; }
        [Column("discount_amt")][Precision(18,2)] public decimal DiscountAmt  { get; set; }
        [Column("taxable_amount")][Precision(18,2)] public decimal TaxableAmount { get; set; }
        [Column("cgst_rate")][Precision(5,2)]     public decimal CgstRate     { get; set; }
        [Column("sgst_rate")][Precision(5,2)]     public decimal SgstRate     { get; set; }
        [Column("igst_rate")][Precision(5,2)]     public decimal IgstRate     { get; set; }
        [Column("cgst_amount")][Precision(18,2)]  public decimal CgstAmount   { get; set; }
        [Column("sgst_amount")][Precision(18,2)]  public decimal SgstAmount   { get; set; }
        [Column("igst_amount")][Precision(18,2)]  public decimal IgstAmount   { get; set; }
        [Column("total_amount")][Precision(18,2)] public decimal TotalAmount  { get; set; }
        [Column("remark")][MaxLength(200)]     public string? Remark        { get; set; }
    }

    [Table("tbl_purchase_invoice")]
    [PrimaryKey(nameof(PiNumber))]
    public class TblPurchaseInvoice
    {
        [Column("pi_number")][MaxLength(30)]   public string  PiNumber         { get; set; } = null!;
        [Column("company_id")][MaxLength(20)]  public string  CompanyId        { get; set; } = null!;
        [Column("vendor_id")][MaxLength(20)]   public string  VendorId         { get; set; } = null!;
        [Column("po_number")][MaxLength(30)]   public string? PoNumber         { get; set; }
        [Column("vendor_invoice_no")][MaxLength(50)] public string? VendorInvoiceNo { get; set; }
        [Column("invoice_date")]               public DateTime InvoiceDate     { get; set; }
        [Column("due_date")]                   public DateTime DueDate         { get; set; }
        [Column("status")][MaxLength(20)]      public string  Status           { get; set; } = "pending";
        [Column("freight_charges")][Precision(18,2)]  public decimal FreightCharges  { get; set; }
        [Column("other_charges")][Precision(18,2)]    public decimal OtherCharges    { get; set; }
        [Column("discount_amount")][Precision(18,2)]  public decimal DiscountAmount  { get; set; }
        [Column("subtotal")][Precision(18,2)]         public decimal Subtotal        { get; set; }
        [Column("cgst_amount")][Precision(18,2)]      public decimal CgstAmount      { get; set; }
        [Column("sgst_amount")][Precision(18,2)]      public decimal SgstAmount      { get; set; }
        [Column("igst_amount")][Precision(18,2)]      public decimal IgstAmount      { get; set; }
        [Column("total_gst_amount")][Precision(18,2)] public decimal TotalGstAmount  { get; set; }
        [Column("round_off")][Precision(18,2)]        public decimal RoundOff        { get; set; }
        [Column("grand_total")][Precision(18,2)]      public decimal GrandTotal      { get; set; }
        [Column("paid_amount")][Precision(18,2)]      public decimal PaidAmount      { get; set; }
        [Column("outstanding_amount")][Precision(18,2)] public decimal OutstandingAmount { get; set; }
        [Column("amount_in_words")][MaxLength(500)]  public string? AmountInWords   { get; set; }
        [Column("supply_place")][MaxLength(100)]     public string? SupplyPlace     { get; set; }
        [Column("remark")][MaxLength(500)]           public string? Remark          { get; set; }
        [Column("create_by")][MaxLength(100)]        public string? CreateBy        { get; set; }
        [Column("create_date")]                      public DateTime CreateDate     { get; set; }
        [Column("create_ip")][MaxLength(45)]         public string? CreateIp        { get; set; }
        [Column("update_by")][MaxLength(100)]        public string? UpdateBy        { get; set; }
        [Column("update_date")]                      public DateTime? UpdateDate    { get; set; }
        [Column("update_ip")][MaxLength(45)]         public string? UpdateIp        { get; set; }
        public ICollection<TblPurchaseInvoiceItem> Items { get; set; } = new List<TblPurchaseInvoiceItem>();
    }

    [Table("tbl_purchase_invoice_item")]
    public class TblPurchaseInvoiceItem
    {
        [Key][Column("rec_id")]                public long    RecId        { get; set; }
        [Column("pi_number")][MaxLength(30)]   public string  PiNumber     { get; set; } = null!;
        [Column("product_id")][MaxLength(50)]  public string  ProductId    { get; set; } = null!;
        [Column("product_name")][MaxLength(300)] public string? ProductName { get; set; }
        [Column("hsn_sac")][MaxLength(20)]     public string? HsnSac       { get; set; }
        [Column("measurement")][MaxLength(30)] public string? Measurement  { get; set; }
        [Column("quantity")][Precision(18,3)]     public decimal Quantity     { get; set; }
        [Column("rate")][Precision(18,4)]         public decimal Rate         { get; set; }
        [Column("discount_pct")][Precision(5,2)]  public decimal DiscountPct { get; set; }
        [Column("discount_amt")][Precision(18,2)] public decimal DiscountAmt { get; set; }
        [Column("taxable_amount")][Precision(18,2)] public decimal TaxableAmount { get; set; }
        [Column("cgst_rate")][Precision(5,2)]     public decimal CgstRate    { get; set; }
        [Column("sgst_rate")][Precision(5,2)]     public decimal SgstRate    { get; set; }
        [Column("igst_rate")][Precision(5,2)]     public decimal IgstRate    { get; set; }
        [Column("cgst_amount")][Precision(18,2)]  public decimal CgstAmount  { get; set; }
        [Column("sgst_amount")][Precision(18,2)]  public decimal SgstAmount  { get; set; }
        [Column("igst_amount")][Precision(18,2)]  public decimal IgstAmount  { get; set; }
        [Column("total_amount")][Precision(18,2)] public decimal TotalAmount { get; set; }
        [Column("remark")][MaxLength(200)]     public string? Remark        { get; set; }
    }

    [Table("tbl_purchase_payment")]
    public class TblPurchasePayment
    {
        [Key][Column("payment_id")]            public long    PaymentId    { get; set; }
        [Column("payment_no")][MaxLength(30)]  public string  PaymentNo    { get; set; } = null!;
        [Column("company_id")][MaxLength(20)]  public string  CompanyId    { get; set; } = null!;
        [Column("vendor_id")][MaxLength(20)]   public string  VendorId     { get; set; } = null!;
        [Column("pi_number")][MaxLength(30)]   public string? PiNumber     { get; set; }
        [Column("payment_date")]               public DateTime PaymentDate  { get; set; }
        [Column("payment_mode")][MaxLength(30)] public string PaymentMode  { get; set; } = "cash";
        [Column("payment_type")][MaxLength(20)] public string PaymentType  { get; set; } = "regular";
        [Column("amount")][Precision(18,2)]    public decimal Amount       { get; set; }
        [Column("bank_ref")][MaxLength(100)]   public string? BankRef      { get; set; }
        [Column("cheque_no")][MaxLength(50)]   public string? ChequeNo     { get; set; }
        [Column("cheque_date")]                public DateTime? ChequeDate  { get; set; }
        [Column("bank_name")][MaxLength(100)]  public string? BankName     { get; set; }
        [Column("tds_deducted")][Precision(18,2)] public decimal TdsDeducted { get; set; }
        [Column("net_paid")][Precision(18,2)]     public decimal NetPaid     { get; set; }
        [Column("notes")][MaxLength(500)]      public string? Notes        { get; set; }
        [Column("is_reconciled")]              public bool    IsReconciled  { get; set; }
        [Column("create_by")][MaxLength(100)]  public string? CreateBy     { get; set; }
        [Column("create_date")]                public DateTime CreateDate   { get; set; }
        [Column("create_ip")][MaxLength(45)]   public string? CreateIp     { get; set; }
    }

    [Table("tbl_purchase_refund")]
    public class TblPurchaseRefund
    {
        [Key][Column("refund_id")]             public long RefundId { get; set; }
        [Column("refund_no")][MaxLength(30)]   public string RefundNo { get; set; } = null!;
        [Column("company_id")][MaxLength(20)]  public string CompanyId { get; set; } = null!;
        [Column("vendor_id")][MaxLength(20)]   public string VendorId { get; set; } = null!;
        [Column("refund_type")][MaxLength(30)] public string RefundType { get; set; } = "advance";
        [Column("pi_number")][MaxLength(30)]   public string? PiNumber { get; set; }
        [Column("return_no")][MaxLength(30)]   public string? ReturnNo { get; set; }
        [Column("refund_date")]                public DateTime RefundDate { get; set; }
        [Column("payment_mode")][MaxLength(30)] public string PaymentMode { get; set; } = "cash";
        [Column("refund_amount")][Precision(18,2)] public decimal RefundAmount { get; set; }
        [Column("bank_ref")][MaxLength(100)]   public string? BankRef { get; set; }
        [Column("cheque_no")][MaxLength(50)]   public string? ChequeNo { get; set; }
        [Column("cheque_date")]                public DateTime? ChequeDate { get; set; }
        [Column("bank_name")][MaxLength(100)]  public string? BankName { get; set; }
        [Column("notes")][MaxLength(500)]      public string? Notes { get; set; }
        [Column("create_by")][MaxLength(100)]  public string? CreateBy { get; set; }
        [Column("create_date")]                public DateTime CreateDate { get; set; }
        [Column("create_ip")][MaxLength(45)]   public string? CreateIp { get; set; }
    }

    [Table("tbl_purchase_cash_bank_ledger")]
    public class TblPurchaseCashBankLedger
    {
        [Key][Column("ledger_id")]             public long LedgerId { get; set; }
        [Column("company_id")][MaxLength(20)]  public string CompanyId { get; set; } = null!;
        [Column("transaction_type")][MaxLength(30)] public string TransactionType { get; set; } = null!;
        [Column("reference_number")][MaxLength(30)] public string ReferenceNumber { get; set; } = null!;
        [Column("transaction_date")]            public DateTime TransactionDate { get; set; }
        [Column("payment_mode")][MaxLength(30)] public string PaymentMode { get; set; } = null!;
        [Column("bank_name")][MaxLength(100)]  public string? BankName { get; set; }
        [Column("account_name")][MaxLength(100)] public string AccountName { get; set; } = null!;
        [Column("bank_ref")][MaxLength(100)]   public string? BankRef { get; set; }
        [Column("debit_amount")][Precision(18,2)] public decimal DebitAmount { get; set; }
        [Column("credit_amount")][Precision(18,2)] public decimal CreditAmount { get; set; }
        [Column("description")][MaxLength(500)] public string? Description { get; set; }
        [Column("create_by")][MaxLength(100)]  public string? CreateBy { get; set; }
        [Column("create_date")]                public DateTime CreateDate { get; set; }
        [Column("create_ip")][MaxLength(45)]   public string? CreateIp { get; set; }
    }

    [Table("tbl_purchase_payment_allocation")]
    public class TblPurchasePaymentAllocation
    {
        [Key][Column("allocation_id")]              public long AllocationId { get; set; }
        [Column("company_id")][MaxLength(20)]       public string CompanyId { get; set; } = null!;
        [Column("payment_id")]                      public long PaymentId { get; set; }
        [Column("payment_no")][MaxLength(30)]        public string PaymentNo { get; set; } = null!;
        [Column("vendor_id")][MaxLength(20)]         public string VendorId { get; set; } = null!;
        [Column("pi_number")][MaxLength(30)]         public string PiNumber { get; set; } = null!;
        [Column("allocated_amount")][Precision(18,2)] public decimal AllocatedAmount { get; set; }
        [Column("create_date")]                     public DateTime CreateDate { get; set; }
        [Column("create_by")][MaxLength(100)]       public string? CreateBy { get; set; }
        [Column("create_ip")][MaxLength(45)]        public string? CreateIp { get; set; }
    }

    [Table("tbl_purchase_return")]
    [PrimaryKey(nameof(ReturnNo))]
    public class TblPurchaseReturn
    {
        [Column("return_no")][MaxLength(30)]   public string  ReturnNo     { get; set; } = null!;
        [Column("company_id")][MaxLength(20)]  public string  CompanyId    { get; set; } = null!;
        [Column("vendor_id")][MaxLength(20)]   public string  VendorId     { get; set; } = null!;
        [Column("pi_number")][MaxLength(30)]   public string? PiNumber     { get; set; }
        [Column("return_date")]                public DateTime ReturnDate   { get; set; }
        [Column("reason")][MaxLength(500)]     public string? Reason       { get; set; }
        [Column("status")][MaxLength(20)]      public string  Status       { get; set; } = "pending";
        [Column("subtotal")][Precision(18,2)]        public decimal Subtotal       { get; set; }
        [Column("total_gst_amount")][Precision(18,2)] public decimal TotalGstAmount { get; set; }
        [Column("grand_total")][Precision(18,2)]     public decimal GrandTotal     { get; set; }
        [Column("credit_note_no")][MaxLength(30)]    public string? CreditNoteNo   { get; set; }
        [Column("remark")][MaxLength(500)]           public string? Remark         { get; set; }
        [Column("create_by")][MaxLength(100)]        public string? CreateBy       { get; set; }
        [Column("create_date")]                      public DateTime CreateDate    { get; set; }
        [Column("create_ip")][MaxLength(45)]         public string? CreateIp       { get; set; }
        public ICollection<TblPurchaseReturnItem> Items { get; set; } = new List<TblPurchaseReturnItem>();
    }

    [Table("tbl_purchase_return_item")]
    public class TblPurchaseReturnItem
    {
        [Key][Column("rec_id")]                public long    RecId        { get; set; }
        [Column("return_no")][MaxLength(30)]   public string  ReturnNo     { get; set; } = null!;
        [Column("product_id")][MaxLength(50)]  public string  ProductId    { get; set; } = null!;
        [Column("product_name")][MaxLength(300)] public string? ProductName { get; set; }
        [Column("quantity")][Precision(18,3)]  public decimal Quantity     { get; set; }
        [Column("rate")][Precision(18,4)]      public decimal Rate         { get; set; }
        [Column("taxable_amount")][Precision(18,2)] public decimal TaxableAmount { get; set; }
        [Column("gst_rate")][Precision(5,2)]   public decimal GstRate     { get; set; }
        [Column("gst_amount")][Precision(18,2)] public decimal GstAmount  { get; set; }
        [Column("total_amount")][Precision(18,2)] public decimal TotalAmount { get; set; }
    }

    [Table("tbl_purchase_ledger")]
    public class TblPurchaseLedger
    {
        [Key][Column("ledger_id")]             public long    LedgerId         { get; set; }
        [Column("company_id")][MaxLength(20)]  public string  CompanyId        { get; set; } = null!;
        [Column("vendor_id")][MaxLength(20)]   public string  VendorId         { get; set; } = null!;
        [Column("reference_type")][MaxLength(30)]   public string  ReferenceType    { get; set; } = null!;
        [Column("reference_number")][MaxLength(50)] public string  ReferenceNumber  { get; set; } = null!;
        [Column("reference_date")]             public DateTime ReferenceDate    { get; set; }
        [Column("debit_amount")][Precision(18,2)]   public decimal DebitAmount  { get; set; }
        [Column("credit_amount")][Precision(18,2)]  public decimal CreditAmount { get; set; }
        [Column("outstanding_amount")][Precision(18,2)] public decimal OutstandingAmount { get; set; }
        [Column("due_date")]                   public DateTime? DueDate         { get; set; }
        [Column("description")][MaxLength(500)] public string? Description     { get; set; }
        [Column("is_active")]                  public bool    IsActive          { get; set; } = true;
        [Column("create_by")][MaxLength(100)]  public string? CreateBy          { get; set; }
        [Column("create_date")]                public DateTime CreateDate        { get; set; }
        [Column("create_ip")][MaxLength(45)]   public string? CreateIp          { get; set; }
    }

    [Table("tbl_stock_movement")]
    public class TblStockMovement
    {
        [Key][Column("movement_id")]           public long    MovementId    { get; set; }
        [Column("company_id")][MaxLength(20)]  public string  CompanyId     { get; set; } = null!;
        [Column("product_id")][MaxLength(50)]  public string  ProductId     { get; set; } = null!;
        [Column("movement_type")][MaxLength(20)]  public string  MovementType  { get; set; } = null!;
        [Column("reference_type")][MaxLength(30)] public string  ReferenceType { get; set; } = null!;
        [Column("reference_no")][MaxLength(50)]   public string  ReferenceNo   { get; set; } = null!;
        [Column("quantity")][Precision(18,3)]  public decimal  Quantity      { get; set; }
        [Column("rate")][Precision(18,4)]      public decimal? Rate          { get; set; }
        [Column("stock_before")][Precision(18,3)] public decimal? StockBefore { get; set; }
        [Column("stock_after")][Precision(18,3)]  public decimal? StockAfter  { get; set; }
        [Column("movement_date")]              public DateTime MovementDate   { get; set; }
        [Column("create_by")][MaxLength(100)]  public string? CreateBy       { get; set; }
        [Column("create_ip")][MaxLength(45)]   public string? CreateIp       { get; set; }
    }
}
