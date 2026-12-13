-- =====================================================================
-- 30_company_jar_stock_table.sql
-- Purpose : The route probe found "Company Jar Stock" (/Item/JarStock/Index) failing with
--           42P01 relation "tbl_company_jar_stock" does not exist on the live database.
--           The table is defined in 01_tables.sql (so fresh builds have it) but was never created
--           on the existing database. This creates it with the same definition, indexes and the
--           audit / branch-guard triggers that 02_functions.sql attaches. No-op where it exists.
-- Safe    : ONLY CREATE ... IF NOT EXISTS / CREATE TRIGGER when missing. No DROP / DELETE / TRUNCATE.
--           Re-runnable.
-- Run     : psql, any time after 02 and 11.
--           1) DRY RUN (ROLLBACK):  psql -h localhost -U <user> -d <db> -f 30_company_jar_stock_table.sql
--           2) REAL RUN (saves):    psql -h localhost -U <user> -d <db> -v do_commit=true -f 30_company_jar_stock_table.sql
--           FULL_DATABASE_BUILD.sql sets do_commit=true for it.
-- =====================================================================
\set ON_ERROR_STOP on
\if :{?do_commit}
\else
\set do_commit false
\endif

BEGIN;

\echo '=== 30 BEFORE: table exists? ==='
SELECT to_regclass('public.tbl_company_jar_stock') IS NOT NULL AS jar_stock_table_exists;

CREATE TABLE IF NOT EXISTS tbl_company_jar_stock (
    jar_stock_id    BIGINT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    bcode           VARCHAR(20) NOT NULL,
    item_id         INT NOT NULL,
    tran_date       DATE NOT NULL,
    qty_in          NUMERIC(14,3) NOT NULL DEFAULT 0 CHECK (qty_in >= 0),
    qty_out         NUMERIC(14,3) NOT NULL DEFAULT 0 CHECK (qty_out >= 0),
    remarks         TEXT,
    created_by      INT REFERENCES tbl_user_master(user_id),
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    CONSTRAINT fk_jar_stock_item_company
        FOREIGN KEY (company_id, item_id)
        REFERENCES tbl_item_master(company_id, item_id),
    CONSTRAINT fk_jar_stock_branch_company
        FOREIGN KEY (company_id, bcode)
        REFERENCES tbl_branch_master(company_id, bcode),
    CONSTRAINT ck_jar_stock_one_direction CHECK (
        (qty_in > 0 AND qty_out = 0) OR (qty_out > 0 AND qty_in = 0))
);

CREATE INDEX IF NOT EXISTS ix_jar_stock_company_bcode
    ON tbl_company_jar_stock (company_id, bcode);
CREATE INDEX IF NOT EXISTS ix_jar_stock_company_item_date
    ON tbl_company_jar_stock (company_id, item_id, tran_date);

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_trigger
                    WHERE tgrelid = 'tbl_company_jar_stock'::regclass
                      AND tgname = 'trg_branch_bcode_guard') THEN
        CREATE TRIGGER trg_branch_bcode_guard
            BEFORE INSERT OR UPDATE OR DELETE ON tbl_company_jar_stock
            FOR EACH ROW EXECUTE FUNCTION fn_branch_bcode_guard();
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_trigger
                    WHERE tgrelid = 'tbl_company_jar_stock'::regclass
                      AND tgname = 'trg_audit') THEN
        CREATE TRIGGER trg_audit
            AFTER INSERT OR UPDATE OR DELETE ON tbl_company_jar_stock
            FOR EACH ROW EXECUTE FUNCTION fn_trg_audit_log('jar_stock_id');
    END IF;
END $$;

\echo
\echo '=== 30 AFTER: table and triggers ==='
SELECT to_regclass('public.tbl_company_jar_stock') IS NOT NULL AS jar_stock_table_exists,
       (SELECT string_agg(tgname, ', ' ORDER BY tgname) FROM pg_trigger
         WHERE tgrelid = 'tbl_company_jar_stock'::regclass AND NOT tgisinternal) AS triggers;

\if :do_commit
COMMIT;
\echo '>>> 30 COMMITTED'
\else
ROLLBACK;
\echo '>>> 30 DRY RUN ONLY - rolled back. Run again with -v do_commit=true to save.'
\endif
