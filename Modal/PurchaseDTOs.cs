using System;
using System.Collections.Generic;

namespace store_app_apis.Modal
{
    // ── Vendor ───────────────────────────────────────────────────────────────
    public class VendorDto
    {
        public string?  VendorId        { get; set; }
        public string   CompanyId       { get; set; } = null!;
        public string   VendorName      { get; set; } = null!;
        public string?  ContactPerson   { get; set; }
        public string?  Email           { get; set; }
        public string?  Phone           { get; set; }
        public string?  Mobile          { get; set; }
        public string?  Address         { get; set; }
        public string?  City            { get; set; }
        public string?  StateName       { get; set; }
        public string?  StateCode       { get; set; }
        public string?  CountryName     { get; set; }
        public string?  Pincode         { get; set; }
        public string?  Gstin           { get; set; }
        public string?  Pan             { get; set; }
        public int      PaymentTermsDays { get; set; } = 30;
        public string?  BankName        { get; set; }
        public string?  BankAccountNo   { get; set; }
        public string?  BankIfsc        { get; set; }
        public decimal  OpeningBalance  { get; set; }
        public decimal  CreditLimit     { get; set; }
        public byte     Rating          { get; set; } = 3;
        public bool     IsActive        { get; set; } = true;
        public string?  Notes           { get; set; }
        // computed read-only
        public decimal  OutstandingBalance { get; set; }
        public DateTime? LastTransactionDate { get; set; }
    }

    public class VendorListDto
    {
        public string  VendorId      { get; set; } = null!;
        public string  CompanyId     { get; set; } = null!;
        public string  VendorName    { get; set; } = null!;
        public string? ContactPerson { get; set; }
        public string? Phone         { get; set; }
        public string? Mobile        { get; set; }
        public string? Email         { get; set; }
        public string? Gstin         { get; set; }
        public string? City          { get; set; }
        public string? StateName     { get; set; }
        public byte    Rating        { get; set; }
        public bool    IsActive      { get; set; }
        public decimal OutstandingBalance { get; set; }
        public decimal CreditLimit   { get; set; }
    }

    // ── Purchase Order ────────────────────────────────────────────────────────
    public class PurchaseOrderItemDto
    {
        public long?   RecId          { get; set; }
        public string  ProductId      { get; set; } = null!;
        public string? ProductName    { get; set; }
        public string? HsnSac         { get; set; }
        public string? Measurement    { get; set; }
        public decimal OrderedQty     { get; set; }
        public decimal ReceivedQty    { get; set; }
        public decimal Rate           { get; set; }
        public decimal DiscountPct    { get; set; }
        public decimal DiscountAmt    { get; set; }
        public decimal TaxableAmount  { get; set; }
        public decimal CgstRate       { get; set; }
        public decimal SgstRate       { get; set; }
        public decimal IgstRate       { get; set; }
        public decimal CgstAmount     { get; set; }
        public decimal SgstAmount     { get; set; }
        public decimal IgstAmount     { get; set; }
        public decimal TotalAmount    { get; set; }
        public string? Remark         { get; set; }
    }

    public class PurchaseOrderDto
    {
        public string?  PoNumber         { get; set; }
        public string   CompanyId        { get; set; } = null!;
        public string   VendorId         { get; set; } = null!;
        public string?  VendorName       { get; set; }
        public DateTime PoDate           { get; set; }
        public DateTime? ExpectedDate    { get; set; }
        public string   Status           { get; set; } = "draft";
        public string?  ReferenceNo      { get; set; }
        public string?  DeliveryAddress  { get; set; }
        public string?  PaymentTerms     { get; set; }
        public string?  ShippingTerms    { get; set; }
        public decimal  FreightCharges   { get; set; }
        public decimal  OtherCharges     { get; set; }
        public decimal  DiscountAmount   { get; set; }
        public decimal  Subtotal         { get; set; }
        public decimal  CgstAmount       { get; set; }
        public decimal  SgstAmount       { get; set; }
        public decimal  IgstAmount       { get; set; }
        public decimal  TotalGstAmount   { get; set; }
        public decimal  GrandTotal       { get; set; }
        public string?  AmountInWords    { get; set; }
        public string?  Remark           { get; set; }
        public string?  ApprovedBy       { get; set; }
        public DateTime? ApprovedDate    { get; set; }
        public List<PurchaseOrderItemDto> Items { get; set; } = new();
    }

    // ── Purchase Invoice ──────────────────────────────────────────────────────
    public class PurchaseInvoiceItemDto
    {
        public long?   RecId          { get; set; }
        public string  ProductId      { get; set; } = null!;
        public string? ProductName    { get; set; }
        public string? HsnSac         { get; set; }
        public string? Measurement    { get; set; }
        public decimal Quantity       { get; set; }
        public decimal Rate           { get; set; }
        public decimal DiscountPct    { get; set; }
        public decimal DiscountAmt    { get; set; }
        public decimal TaxableAmount  { get; set; }
        public decimal CgstRate       { get; set; }
        public decimal SgstRate       { get; set; }
        public decimal IgstRate       { get; set; }
        public decimal CgstAmount     { get; set; }
        public decimal SgstAmount     { get; set; }
        public decimal IgstAmount     { get; set; }
        public decimal TotalAmount    { get; set; }
        public string? Remark         { get; set; }
    }

    public class PurchaseInvoiceDto
    {
        public string?  PiNumber         { get; set; }
        public string   CompanyId        { get; set; } = null!;
        public string   VendorId         { get; set; } = null!;
        public string?  VendorName       { get; set; }
        public string?  PoNumber         { get; set; }
        public string?  VendorInvoiceNo  { get; set; }
        public DateTime InvoiceDate      { get; set; }
        public DateTime DueDate          { get; set; }
        public string   Status           { get; set; } = "pending";
        public decimal  FreightCharges   { get; set; }
        public decimal  OtherCharges     { get; set; }
        public decimal  DiscountAmount   { get; set; }
        public decimal  Subtotal         { get; set; }
        public decimal  CgstAmount       { get; set; }
        public decimal  SgstAmount       { get; set; }
        public decimal  IgstAmount       { get; set; }
        public decimal  TotalGstAmount   { get; set; }
        public decimal  RoundOff         { get; set; }
        public decimal  GrandTotal       { get; set; }
        public decimal  PaidAmount       { get; set; }
        public decimal  OutstandingAmount { get; set; }
        public string?  AmountInWords    { get; set; }
        public string?  SupplyPlace      { get; set; }
        public string?  Remark           { get; set; }
        public List<PurchaseInvoiceItemDto> Items { get; set; } = new();
    }

    // ── Purchase Payment ──────────────────────────────────────────────────────
    public class PurchasePaymentDto
    {
        public long?    PaymentId    { get; set; }
        public string?  PaymentNo     { get; set; }
        public string   CompanyId     { get; set; } = null!;
        public string   VendorId      { get; set; } = null!;
        public string?  VendorName    { get; set; }
        public string?  PiNumber      { get; set; }
        public DateTime PaymentDate   { get; set; }
        public string   PaymentMode   { get; set; } = "cash";
        public string   PaymentType   { get; set; } = "regular";
        public decimal  Amount        { get; set; }
        public string?  BankRef       { get; set; }
        public string?  ChequeNo      { get; set; }
        public DateTime? ChequeDate   { get; set; }
        public string?  BankName      { get; set; }
        public decimal  TdsDeducted   { get; set; }
        public decimal  NetPaid       { get; set; }
        public decimal  AllocatedAmount { get; set; }
        public decimal  AvailableAmount { get; set; }
        public string?  Notes         { get; set; }
        public bool     IsReconciled  { get; set; }
    }

    public class PurchasePaymentAllocationRequest
    {
        public List<PurchasePaymentAllocationItemDto> Allocations { get; set; } = new();
    }

    public class PurchasePaymentAllocationItemDto
    {
        public string PiNumber { get; set; } = null!;
        public decimal Amount { get; set; }
    }

    // ── Vendor Refund ────────────────────────────────────────────────────────
    public class PurchaseRefundDto
    {
        public long? RefundId { get; set; }
        public string? RefundNo { get; set; }
        public string CompanyId { get; set; } = null!;
        public string VendorId { get; set; } = null!;
        public string? VendorName { get; set; }
        public string RefundType { get; set; } = "advance";
        public string? PiNumber { get; set; }
        public string? ReturnNo { get; set; }
        public DateTime RefundDate { get; set; }
        public string PaymentMode { get; set; } = "cash";
        public decimal RefundAmount { get; set; }
        public string? BankRef { get; set; }
        public string? ChequeNo { get; set; }
        public DateTime? ChequeDate { get; set; }
        public string? BankName { get; set; }
        public string? Notes { get; set; }
    }

    public class PurchaseCashBankLedgerDto
    {
        public long LedgerId { get; set; }
        public string TransactionType { get; set; } = null!;
        public string ReferenceNumber { get; set; } = null!;
        public DateTime TransactionDate { get; set; }
        public string PaymentMode { get; set; } = null!;
        public string? BankName { get; set; }
        public string AccountName { get; set; } = null!;
        public string? BankRef { get; set; }
        public decimal DebitAmount { get; set; }
        public decimal CreditAmount { get; set; }
        public string? Description { get; set; }
    }

    // ── Purchase Return ───────────────────────────────────────────────────────
    public class PurchaseReturnItemDto
    {
        public string  ProductId     { get; set; } = null!;
        public string? ProductName   { get; set; }
        public decimal Quantity      { get; set; }
        public decimal Rate          { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal GstRate       { get; set; }
        public decimal GstAmount     { get; set; }
        public decimal TotalAmount   { get; set; }
    }

    public class PurchaseReturnDto
    {
        public string?  ReturnNo      { get; set; }
        public string   CompanyId     { get; set; } = null!;
        public string   VendorId      { get; set; } = null!;
        public string?  VendorName    { get; set; }
        public string?  PiNumber      { get; set; }
        public DateTime ReturnDate    { get; set; }
        public DateTime? DueDate      { get; set; }
        public bool     IsOverdue     { get; set; }
        public int      DaysOverdue   { get; set; }
        public string?  Reason        { get; set; }
        public string   Status        { get; set; } = "pending";
        public decimal  Subtotal      { get; set; }
        public decimal  TotalGstAmount { get; set; }
        public decimal  GrandTotal    { get; set; }
        public decimal  RefundedAmount { get; set; }
        public decimal  OutstandingAmount { get; set; }
        public string?  CreditNoteNo  { get; set; }
        public string?  Remark        { get; set; }
        public List<PurchaseReturnItemDto> Items { get; set; } = new();
    }

    // ── Ledger ────────────────────────────────────────────────────────────────
    public class PurchaseLedgerDto
    {
        public long    LedgerId          { get; set; }
        public string  VendorId          { get; set; } = null!;
        public string  ReferenceType     { get; set; } = null!;
        public string  ReferenceNumber   { get; set; } = null!;
        public DateTime ReferenceDate    { get; set; }
        public decimal DebitAmount       { get; set; }
        public decimal CreditAmount      { get; set; }
        public decimal OutstandingAmount { get; set; }
        public DateTime? DueDate         { get; set; }
        public string? Description       { get; set; }
        public string? RelatedReference  { get; set; }
        public string? PaymentMode       { get; set; }
        public decimal RefundAmount      { get; set; }
        public bool IsOverdue             { get; set; }
        public int DaysOverdue            { get; set; }
    }

    public class PurchaseRegisterRowDto
    {
        public string PiNumber { get; set; } = null!;
        public DateTime InvoiceDate { get; set; }
        public string VendorName { get; set; } = null!;
        public decimal Subtotal { get; set; }
        public decimal TotalGstAmount { get; set; }
        public decimal GrandTotal { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal OutstandingAmount { get; set; }
        public string Status { get; set; } = null!;
    }

    public class VendorOutstandingDto
    {
        public string VendorId { get; set; } = null!;
        public string VendorName { get; set; } = null!;
        public string? Gstin { get; set; }
        public decimal TotalPurchased { get; set; }
        public decimal TotalPaid { get; set; }
        public decimal OutstandingAmount { get; set; }
        public decimal OverdueAmount { get; set; }
        public int OverdueInvoices { get; set; }
        public DateTime? OldestDueDate { get; set; }
    }

    public class PurchaseStockSummaryDto
    {
        public string ProductId { get; set; } = null!;
        public string? ProductName { get; set; }
        public decimal StockQty { get; set; }
        public decimal MinStockQty { get; set; }
        public decimal ReorderLevel { get; set; }
        public decimal? LastPurchaseRate { get; set; }
        public DateTime? LastPurchaseDate { get; set; }
        public bool IsBelowReorder { get; set; }
        public bool IsOutOfStock { get; set; }
    }

    // ── Query params ──────────────────────────────────────────────────────────
    public class VendorSearchQuery
    {
        public string?  CompanyId  { get; set; }
        public string?  Filter     { get; set; }
        public bool?    ActiveOnly { get; set; } = true;
        public int      Page       { get; set; } = 1;
        public int      PageSize   { get; set; } = 50;
    }
}
