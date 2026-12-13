ALTER TABLE public.tbl_company_profile
    ADD COLUMN IF NOT EXISTS company_qr_path TEXT;
