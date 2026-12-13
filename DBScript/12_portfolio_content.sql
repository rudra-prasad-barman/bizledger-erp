-- Apply after the base schema has created tbl_company_profile, tbl_user_master,
-- and the Admin menu. Safe to run again after an interrupted deployment.
BEGIN;

CREATE TABLE IF NOT EXISTS tbl_company_portfolio (
    company_id      INT PRIMARY KEY REFERENCES tbl_company_profile(company_id) ON DELETE CASCADE,
    content_json    JSONB NOT NULL CHECK (jsonb_typeof(content_json) = 'object'),
    updated_by      INT REFERENCES tbl_user_master(user_id) ON DELETE SET NULL,
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);

DO $$
DECLARE
    v_menu_id INT;
BEGIN
    IF NOT EXISTS (
        SELECT 1
          FROM tbl_manu
         WHERE manu_code = 10
           AND menu_upper_code = 0
    ) THEN
        RAISE EXCEPTION 'Admin parent menu (manu_code 10) is missing.';
    END IF;

    SELECT menu_id
      INTO v_menu_id
      FROM tbl_manu
     WHERE manu_code IS NULL
       AND lower(menu_name) = 'portfolio'
     ORDER BY menu_id
     LIMIT 1;

    IF v_menu_id IS NULL THEN
        INSERT INTO tbl_manu (
            menu_name, menu_api_endpoint, menu_icon,
            manu_code, menu_upper_code, display_order
        )
        VALUES (
            'Portfolio', '/Admin/Portfolio/Index', NULL,
            NULL, 10, 13
        );
    ELSE
        UPDATE tbl_manu
           SET menu_name = 'Portfolio',
               menu_api_endpoint = '/Admin/Portfolio/Index',
               menu_upper_code = 10,
               display_order = 13,
               islock = FALSE
         WHERE menu_id = v_menu_id;
    END IF;
END $$;

COMMIT;
