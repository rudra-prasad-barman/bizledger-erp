-- Add type-based menu permissions required by DashboardRepository,
-- MenuRepository, and UserAdminRepository. Existing user grants are
-- consolidated conservatively: a type receives a grant only when every
-- assigned user already had that grant.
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
    CONSTRAINT uq_user_type_menupermission
        UNIQUE (company_id, user_type_id, menu_id),
    CONSTRAINT fk_user_type_menupermission_type
        FOREIGN KEY (company_id, user_type_id)
        REFERENCES tbl_user_type_master(company_id, user_type_id) ON DELETE CASCADE
);

INSERT INTO tbl_user_type_menupermission (
    company_id, user_type_id, menu_id,
    can_view, can_add, can_update, can_delete, can_export, can_approve
)
SELECT u.company_id, u.user_type_id, m.menu_id,
       bool_and(COALESCE(mp.can_view, FALSE)),
       bool_and(COALESCE(ua.can_add, FALSE)),
       bool_and(COALESCE(ua.can_update, FALSE)),
       bool_and(COALESCE(ua.can_delete, FALSE)),
       bool_and(COALESCE(ua.can_export, FALSE)),
       bool_and(COALESCE(ua.can_approve, FALSE))
  FROM tbl_user_master u
 CROSS JOIN tbl_manu m
  LEFT JOIN tbl_menupermission mp
    ON mp.company_id = u.company_id
   AND mp.user_id = u.user_id
   AND mp.menu_id = m.menu_id
  LEFT JOIN tbl_user_accesstype_master ua
    ON ua.company_id = u.company_id
   AND ua.user_id = u.user_id
   AND ua.menu_id = m.menu_id
 WHERE u.user_type_id IS NOT NULL
   AND m.manu_code IS NULL
 GROUP BY u.company_id, u.user_type_id, m.menu_id
ON CONFLICT (company_id, user_type_id, menu_id) DO NOTHING;

CREATE INDEX IF NOT EXISTS ix_user_type_menupermission_type
    ON tbl_user_type_menupermission (company_id, user_type_id, menu_id);

COMMIT;
