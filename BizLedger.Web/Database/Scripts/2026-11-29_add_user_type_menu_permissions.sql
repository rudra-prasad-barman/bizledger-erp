BEGIN;

CREATE TABLE IF NOT EXISTS tbl_user_type_menupermission (
    permission_id   INT GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    company_id      INT NOT NULL,
    user_type_id    INT NOT NULL,
    menu_id         INT NOT NULL REFERENCES tbl_manu(menu_id) ON DELETE CASCADE,
    can_view        BOOLEAN NOT NULL DEFAULT FALSE,
    can_add         BOOLEAN NOT NULL DEFAULT FALSE,
    can_update      BOOLEAN NOT NULL DEFAULT FALSE,
    can_delete      BOOLEAN NOT NULL DEFAULT FALSE,
    can_export      BOOLEAN NOT NULL DEFAULT FALSE,
    can_approve     BOOLEAN NOT NULL DEFAULT FALSE,
    CONSTRAINT uq_user_type_menupermission UNIQUE (company_id, user_type_id, menu_id),
    CONSTRAINT fk_user_type_menupermission_type
        FOREIGN KEY (company_id, user_type_id)
        REFERENCES tbl_user_type_master(company_id, user_type_id)
        ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_user_type_menupermission_menu
    ON tbl_user_type_menupermission (company_id, user_type_id, menu_id);

WITH typed_users AS (
    SELECT u.company_id, u.user_type_id, u.user_id
      FROM tbl_user_master u
     WHERE u.user_type_id IS NOT NULL
       AND u.is_active
       AND NOT u.islock
       AND upper(btrim(u.user_role)) <> 'ADMIN'
),
permissions_by_type AS (
    SELECT u.company_id,
           u.user_type_id,
           m.menu_id,
           bool_and(COALESCE(view_permission.can_view, FALSE)) AS can_view,
           bool_and(COALESCE(action_permission.can_add, FALSE)) AS can_add,
           bool_and(COALESCE(action_permission.can_update, FALSE)) AS can_update,
           bool_and(COALESCE(action_permission.can_delete, FALSE)) AS can_delete,
           bool_and(COALESCE(action_permission.can_export, FALSE)) AS can_export,
           bool_and(COALESCE(action_permission.can_approve, FALSE)) AS can_approve
      FROM typed_users u
      CROSS JOIN tbl_manu m
      JOIN tbl_manu parent
        ON parent.manu_code = m.menu_upper_code
       AND parent.menu_upper_code = 0
       AND NOT parent.islock
      LEFT JOIN tbl_menupermission view_permission
        ON view_permission.company_id = u.company_id
       AND view_permission.user_id = u.user_id
       AND view_permission.menu_id = m.menu_id
      LEFT JOIN tbl_user_accesstype_master action_permission
        ON action_permission.company_id = u.company_id
       AND action_permission.user_id = u.user_id
       AND action_permission.menu_id = m.menu_id
     WHERE m.manu_code IS NULL
       AND NOT m.islock
     GROUP BY u.company_id, u.user_type_id, m.menu_id
)
INSERT INTO tbl_user_type_menupermission (
    company_id, user_type_id, menu_id, can_view, can_add, can_update,
    can_delete, can_export, can_approve
)
SELECT company_id, user_type_id, menu_id, can_view, can_add, can_update,
       can_delete, can_export, can_approve
  FROM permissions_by_type
ON CONFLICT (company_id, user_type_id, menu_id) DO NOTHING;

COMMIT;
