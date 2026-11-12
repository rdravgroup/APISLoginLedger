IF COL_LENGTH('tbl_user', 'must_change_password') IS NULL
BEGIN
    ALTER TABLE tbl_user
    ADD must_change_password bit NOT NULL
        CONSTRAINT DF_tbl_user_must_change_password DEFAULT 0;
END;