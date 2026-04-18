-- Add purchase rate and purchase rate date to Tbl_product
ALTER TABLE dbo.Tbl_product
ADD purchase_rate numeric(18,3) NULL,
    purchase_rate_date datetime NULL;

-- Optional: update existing products to set a default purchase rate (uncomment if needed)
-- UPDATE dbo.Tbl_product SET purchase_rate = 0 WHERE purchase_rate IS NULL;
