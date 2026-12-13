BEGIN;

ALTER TABLE tbl_item_master
    ADD COLUMN IF NOT EXISTS purchase_rate_unit_id INT,
    ADD COLUMN IF NOT EXISTS sale_rate_unit_id INT;

UPDATE tbl_item_master
   SET purchase_rate_unit_id = primary_unit_id
 WHERE purchase_rate_unit_id IS NULL;

UPDATE tbl_item_master
   SET sale_rate_unit_id = primary_unit_id
 WHERE sale_rate_unit_id IS NULL;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
          FROM pg_constraint
         WHERE conname = 'fk_item_purchase_rate_unit_company'
           AND conrelid = 'tbl_item_master'::regclass
    ) THEN
        ALTER TABLE tbl_item_master
            ADD CONSTRAINT fk_item_purchase_rate_unit_company
            FOREIGN KEY (company_id, purchase_rate_unit_id)
            REFERENCES tbl_unit_master(company_id, unit_id);
    END IF;
    IF NOT EXISTS (
        SELECT 1
          FROM pg_constraint
         WHERE conname = 'fk_item_sale_rate_unit_company'
           AND conrelid = 'tbl_item_master'::regclass
    ) THEN
        ALTER TABLE tbl_item_master
            ADD CONSTRAINT fk_item_sale_rate_unit_company
            FOREIGN KEY (company_id, sale_rate_unit_id)
            REFERENCES tbl_unit_master(company_id, unit_id);
    END IF;
END $$;

COMMIT;
