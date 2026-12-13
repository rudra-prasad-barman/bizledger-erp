-- Repair menu rows left visible without a usable local application endpoint.
-- Rollback: restore a valid local endpoint before setting any affected row active.

BEGIN;

UPDATE tbl_manu
   SET islock = TRUE
 WHERE manu_code IS NULL
   AND islock = FALSE
   AND (
       menu_api_endpoint IS NULL
       OR btrim(menu_api_endpoint) = ''
       OR left(menu_api_endpoint, 1) <> '/'
       OR left(menu_api_endpoint, 2) = '//'
       OR position(chr(92) IN menu_api_endpoint) > 0
   );

COMMIT;
