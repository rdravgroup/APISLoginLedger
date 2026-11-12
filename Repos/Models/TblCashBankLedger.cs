using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace store_app_apis.Repos.Models
{
    [Table("tbl_cashbank_ledger")]
    public class TblCashBankLedger
    {
        [Key]
        [Column("ledger_id")]
        public long LedgerId { get; set; }

        [Column("company_id")]
        [MaxLength(20)]
        public string CompanyId { get; set; } = null!;

        [Column("transaction_type")]
        [MaxLength(30)]
        public string TransactionType { get; set; } = null!;

        [Column("reference_number")]
        [MaxLength(30)]
        public string ReferenceNumber { get; set; } = null!;

        [Column("transaction_date")]
        public DateTime TransactionDate { get; set; }

        [Column("payment_mode")]
        [MaxLength(30)]
        public string PaymentMode { get; set; } = null!;

        [Column("bank_name")]
        [MaxLength(100)]
        public string? BankName { get; set; }

        [Column("account_name")]
        [MaxLength(100)]
        public string AccountName { get; set; } = null!;

        [Column("bank_ref")]
        [MaxLength(100)]
        public string? BankRef { get; set; }

        [Column("cheque_no")]
        [MaxLength(50)]
        public string? ChequeNo { get; set; }

        [Column("cheque_date")]
        public DateTime? ChequeDate { get; set; }

        [Column("debit_amount")]
        [Precision(18, 2)]
        public decimal DebitAmount { get; set; }

        [Column("credit_amount")]
        [Precision(18, 2)]
        public decimal CreditAmount { get; set; }

        [Column("description")]
        [MaxLength(500)]
        public string? Description { get; set; }

        [Column("create_by")]
        [MaxLength(100)]
        public string? CreateBy { get; set; }

        [Column("create_date")]
        public DateTime CreateDate { get; set; }

        [Column("create_ip")]
        [MaxLength(45)]
        public string? CreateIp { get; set; }
    }
}
