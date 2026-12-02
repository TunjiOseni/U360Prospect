
-- U360Prospect
-- Migration: Add AUTH_VERSION
-- Environment: Development
-- Owner: U360PROSPECT
-- Purpose: Invalidate authentication cookies after authorization changes.

SET SERVEROUTPUT ON;

DECLARE
    v_count NUMBER;
BEGIN
    SELECT COUNT(*)
    INTO v_count
    FROM ALL_TAB_COLUMNS
    WHERE OWNER = 'U360PROSPECT'
      AND TABLE_NAME = 'APP_USERS'
      AND COLUMN_NAME = 'AUTH_VERSION';

    IF v_count = 0 THEN
        EXECUTE IMMEDIATE '
            ALTER TABLE U360PROSPECT.APP_USERS
            ADD (AUTH_VERSION NUMBER(10,0) DEFAULT 1 NOT NULL)
        ';

        DBMS_OUTPUT.PUT_LINE(
            'AUTH_VERSION successfully added.'
        );
    ELSE
        DBMS_OUTPUT.PUT_LINE(
            'AUTH_VERSION already exists. No change made.'
        );
    END IF;
END;
/

SELECT COUNT(*) AS INVALID_AUTH_VERSIONS
FROM U360PROSPECT.APP_USERS
WHERE AUTH_VERSION IS NULL
   OR AUTH_VERSION < 1;
