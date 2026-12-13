-- =====================================================================
-- 29_menu_route_probe_fixes.sql
-- Purpose : Fix menu endpoints that the route probe (tools\probe_menu_routes.ps1) found pointing at
--           a placeholder page. Scripts 26/27 gave the restored HRM / Designation / Jar Stock rows
--           conventional-route endpoints, but these pages are attribute-routed:
--             /Admin/Admin/Designation  -> /Admin/Designation/Index
--             /Inventory/Item/JarStock  -> /Item/JarStock/Index
--             /HRM/Hrm/Department       -> /HRM/Department/Index
--             /HRM/Hrm/Employee         -> /HRM/Employee/Index
--             /HRM/Hrm/Salary           -> /HRM/Salary/Index
--             /HRM/Hrm/Punches          -> /HRM/Attendance/Punches
--             /HRM/Hrm/Generate         -> /HRM/Salary/Generate
--             /HRM/Hrm/Payments         -> /HRM/Salary/Payments
--             /HRM/Hrm/Attendance       -> /HRM/Attendance/Index
--           Rows are matched by (old endpoint, menu name), not by menu_id, so this also holds on a
--           fresh build where ids differ. A row is skipped if another visible row already uses the
--           new endpoint.
-- Safe    : ONLY UPDATE of tbl_manu.menu_api_endpoint. No INSERT / DELETE / DROP / TRUNCATE. Re-runnable.
-- Run     : psql, after 26, 27 and 28.
--           1) DRY RUN (ROLLBACK):  psql -h localhost -U <user> -d <db> -f 29_menu_route_probe_fixes.sql
--           2) REAL RUN (saves):    psql -h localhost -U <user> -d <db> -v do_commit=true -f 29_menu_route_probe_fixes.sql
--           FULL_DATABASE_BUILD.sql sets do_commit=true for it.
-- Rollback: the changed rows (old -> new endpoint) are listed in the output; the pre-repair state is
--           in tbl_manu_backup_20261206.
-- =====================================================================
\set ON_ERROR_STOP on
\if :{?do_commit}
\else
\set do_commit false
\endif

BEGIN;

CREATE TEMP TABLE _route29 (menu_name TEXT, old_ep TEXT, new_ep TEXT) ON COMMIT DROP;
INSERT INTO _route29 VALUES
    ('Designation Master',    '/Admin/Admin/Designation', '/Admin/Designation/Index'),
    ('Company Jar Stock',     '/Inventory/Item/JarStock', '/Item/JarStock/Index'),
    ('Department Master',     '/HRM/Hrm/Department',      '/HRM/Department/Index'),
    ('Employee Registration', '/HRM/Hrm/Employee',        '/HRM/Employee/Index'),
    ('Employee Salary',       '/HRM/Hrm/Salary',          '/HRM/Salary/Index'),
    ('In Out Time',           '/HRM/Hrm/Punches',         '/HRM/Attendance/Punches'),
    ('Salary Generate',       '/HRM/Hrm/Generate',        '/HRM/Salary/Generate'),
    ('Salary Payment',        '/HRM/Hrm/Payments',        '/HRM/Salary/Payments'),
    ('Attendance',            '/HRM/Hrm/Attendance',      '/HRM/Attendance/Index');

CREATE TEMP TABLE _changed29 (menu_id INT, menu_name TEXT, old_ep TEXT, new_ep TEXT) ON COMMIT DROP;

WITH upd AS (
    UPDATE tbl_manu m
       SET menu_api_endpoint = r.new_ep
      FROM _route29 r
     WHERE m.menu_api_endpoint = r.old_ep
       AND lower(btrim(m.menu_name)) = lower(r.menu_name)
       AND NOT EXISTS (SELECT 1 FROM tbl_manu x
                        WHERE x.menu_id <> m.menu_id AND NOT x.islock
                          AND x.menu_api_endpoint = r.new_ep)
    RETURNING m.menu_id, m.menu_name, r.old_ep, r.new_ep)
INSERT INTO _changed29 SELECT * FROM upd;

\echo
\echo '=== 29 ROWS CHANGED IN THIS RUN ==='
SELECT * FROM _changed29 ORDER BY menu_id;

\echo
\echo '=== 29 CHECK: rows still on an old endpoint (must be empty) ==='
SELECT m.menu_id, m.menu_name, m.menu_api_endpoint, m.islock
  FROM tbl_manu m JOIN _route29 r ON m.menu_api_endpoint = r.old_ep
 ORDER BY m.menu_id;

\if :do_commit
COMMIT;
\echo '>>> 29 COMMITTED'
\else
ROLLBACK;
\echo '>>> 29 DRY RUN ONLY - rolled back. Run again with -v do_commit=true to save.'
\endif
