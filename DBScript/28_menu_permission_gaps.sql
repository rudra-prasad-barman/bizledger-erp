-- =====================================================================
-- 28_menu_permission_gaps.sql
-- Purpose : Menu rows added by later scripts (e.g. Expenses / Customers from 18, Portfolio from 12)
--           were created without permission rows, so a non-admin user of a type that can see the
--           parent section never gets them (admins are not affected: they bypass permissions).
--           Rule (same as 26): a visible child menu with NO permission row for a user / user type
--           gets a copy of that user's / type's row for the parent menu - only where the parent
--           row has can_view = TRUE. Existing rows (including explicit "no") are never changed.
-- Safe    : ONLY INSERT ... ON CONFLICT DO NOTHING. No UPDATE / DELETE / DROP / TRUNCATE. Re-runnable.
-- Run     : psql, after 26 and 27.
--           1) DRY RUN (ROLLBACK):  psql -h localhost -U <user> -d <db> -f 28_menu_permission_gaps.sql
--           2) REAL RUN (saves):    psql -h localhost -U <user> -d <db> -v do_commit=true -f 28_menu_permission_gaps.sql
--           FULL_DATABASE_BUILD.sql sets do_commit=true for it.
-- Rollback: the inserted rows are listed in the output; compare with the *_backup_20261206 tables
--           (snapshot from 26) to identify them.
-- =====================================================================
\set ON_ERROR_STOP on
\if :{?do_commit}
\else
\set do_commit false
\endif

BEGIN;

CREATE TEMP TABLE _perm_added (kind TEXT, principal INT, menu_id INT) ON COMMIT DROP;

-- Per-user permissions
WITH ins AS (
    INSERT INTO tbl_menupermission (company_id, user_id, menu_id, can_view)
    SELECT pp.company_id, pp.user_id, c.menu_id, pp.can_view
      FROM tbl_manu c
      JOIN tbl_manu p  ON p.manu_code = c.menu_upper_code AND p.menu_upper_code = 0
      JOIN tbl_menupermission pp ON pp.menu_id = p.menu_id AND pp.can_view
     WHERE c.manu_code IS NULL
       AND NOT c.islock
       AND NOT EXISTS (SELECT 1 FROM tbl_menupermission x
                        WHERE x.company_id = pp.company_id AND x.user_id = pp.user_id
                          AND x.menu_id = c.menu_id)
    ON CONFLICT DO NOTHING
    RETURNING user_id, menu_id)
INSERT INTO _perm_added SELECT 'user', user_id, menu_id FROM ins;

-- Per-user-type permissions
WITH ins AS (
    INSERT INTO tbl_user_type_menupermission (
        company_id, user_type_id, menu_id,
        can_view, can_add, can_update, can_delete, can_export, can_approve)
    SELECT pp.company_id, pp.user_type_id, c.menu_id,
           pp.can_view, pp.can_add, pp.can_update, pp.can_delete, pp.can_export, pp.can_approve
      FROM tbl_manu c
      JOIN tbl_manu p  ON p.manu_code = c.menu_upper_code AND p.menu_upper_code = 0
      JOIN tbl_user_type_menupermission pp ON pp.menu_id = p.menu_id AND pp.can_view
     WHERE c.manu_code IS NULL
       AND NOT c.islock
       AND NOT EXISTS (SELECT 1 FROM tbl_user_type_menupermission x
                        WHERE x.company_id = pp.company_id AND x.user_type_id = pp.user_type_id
                          AND x.menu_id = c.menu_id)
    ON CONFLICT DO NOTHING
    RETURNING user_type_id, menu_id)
INSERT INTO _perm_added SELECT 'user_type', user_type_id, menu_id FROM ins;

\echo
\echo '=== 28 PERMISSION ROWS ADDED IN THIS RUN ==='
SELECT a.kind, a.principal, a.menu_id, m.menu_name
  FROM _perm_added a JOIN tbl_manu m USING (menu_id)
 ORDER BY a.kind, a.principal, a.menu_id;

\echo
\echo '=== 28 CHECK: visible child menus still without a row where the parent is viewable (must be empty) ==='
SELECT 'user' AS kind, pp.user_id AS principal, c.menu_id, c.menu_name
  FROM tbl_manu c
  JOIN tbl_manu p ON p.manu_code = c.menu_upper_code AND p.menu_upper_code = 0
  JOIN tbl_menupermission pp ON pp.menu_id = p.menu_id AND pp.can_view
 WHERE c.manu_code IS NULL AND NOT c.islock
   AND NOT EXISTS (SELECT 1 FROM tbl_menupermission x
                    WHERE x.company_id = pp.company_id AND x.user_id = pp.user_id AND x.menu_id = c.menu_id)
UNION ALL
SELECT 'user_type', pp.user_type_id, c.menu_id, c.menu_name
  FROM tbl_manu c
  JOIN tbl_manu p ON p.manu_code = c.menu_upper_code AND p.menu_upper_code = 0
  JOIN tbl_user_type_menupermission pp ON pp.menu_id = p.menu_id AND pp.can_view
 WHERE c.manu_code IS NULL AND NOT c.islock
   AND NOT EXISTS (SELECT 1 FROM tbl_user_type_menupermission x
                    WHERE x.company_id = pp.company_id AND x.user_type_id = pp.user_type_id
                      AND x.menu_id = c.menu_id);

\if :do_commit
COMMIT;
\echo '>>> 28 COMMITTED'
\else
ROLLBACK;
\echo '>>> 28 DRY RUN ONLY - rolled back. Run again with -v do_commit=true to save.'
\endif
