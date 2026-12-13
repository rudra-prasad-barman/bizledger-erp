BEGIN;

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
       AND lower(menu_name) = 'branding'
     ORDER BY menu_id
     LIMIT 1;

    IF v_menu_id IS NULL THEN
        INSERT INTO tbl_manu (
            menu_name, menu_api_endpoint, menu_icon,
            manu_code, menu_upper_code, display_order
        )
        VALUES (
            'Branding', '/Master/Branding/Index', NULL,
            NULL, 10, 12
        );
    ELSE
        UPDATE tbl_manu
           SET menu_name = 'Branding',
               menu_api_endpoint = '/Master/Branding/Index',
               menu_upper_code = 10,
               display_order = 12
         WHERE menu_id = v_menu_id;
    END IF;
END $$;

COMMIT;
