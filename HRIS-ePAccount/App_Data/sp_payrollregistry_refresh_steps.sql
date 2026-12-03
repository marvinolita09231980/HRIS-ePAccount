-- ============================================================
-- Description : Run the two staging-refresh procedures and log
--               each one to the EXISTING success / error tables
--               using src = 'remittance_info_refresh'.
--
--               Procedures executed (in order):
--                 1) sp_refresh_staging_payrollregistry_info_HRIS_ACT_tbl
--                 2) sp_refresh_staging_vw_payrollregistry_info3_HRIS_ACT_tbl
--
--               Triggered by a NEW SQL Agent job
--                 JOB_RefreshRemittanceInfo
--               (does NOT touch JOB_RefreshPayrollRegistry).
--
--               Status / log are read via the existing
--               sp_get_latest_payrollregistry_refresh_log with
--               @p_src = 'remittance_info_refresh'.
--
-- HOW TO RUN  : Execute against HRIS_ACT database, then run the
--               JOB CREATION block (at the bottom) against msdb.
-- ============================================================

-- ------------------------------------------------------------
-- 1) Job param table (year + requester)  -- new flow only
-- ------------------------------------------------------------
IF OBJECT_ID('dbo.remittance_info_refresh_job_params', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.remittance_info_refresh_job_params
    (
        payroll_year  VARCHAR(4)   NOT NULL,
        requested_by  VARCHAR(50)  NULL,
        requested_at  DATETIME2    NOT NULL DEFAULT SYSDATETIME()
    );
END
GO

-- ------------------------------------------------------------
-- 2) Wrapper -- called by the new SQL Agent job
--
--    Each procedure call writes ONE row to the existing log
--    tables, tagged with src = 'remittance_info_refresh' and
--    err_source = <proc_name> so it appears in the existing
--    Refresh Log panel when filtered by that src.
-- ------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_run_remittance_info_refresh
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @batch_id      UNIQUEIDENTIFIER = NEWID();
    DECLARE @payroll_year  VARCHAR(4);
    DECLARE @src           VARCHAR(50)       = 'remittance_info_refresh';
    DECLARE @started_at    DATETIME2;
    DECLARE @proc_name     NVARCHAR(255);
    DECLARE @err_msg       NVARCHAR(MAX);

    SELECT TOP 1 @payroll_year = payroll_year
    FROM dbo.remittance_info_refresh_job_params
    ORDER BY requested_at DESC;

    IF @payroll_year IS NULL
    BEGIN
        RAISERROR('remittance_info_refresh_job_params is empty.', 16, 1);
        RETURN;
    END

    -- =========================================================
    -- Step 1 : sp_refresh_staging_payrollregistry_info_HRIS_ACT_tbl
    -- =========================================================
    SET @proc_name  = N'sp_refresh_staging_payrollregistry_info_HRIS_ACT_tbl';
    SET @started_at = SYSDATETIME();

    BEGIN TRY
        EXEC dbo.sp_refresh_staging_payrollregistry_info_HRIS_ACT_tbl;

        INSERT INTO dbo.payrollregistry_refresh_success_tbl
            (batch_id, payroll_year, src, err_source,
             result_msg, started_at, finished_at)
        VALUES
            (@batch_id, @payroll_year, @src, @proc_name,
             @proc_name + N' completed successfully.',
             @started_at, SYSDATETIME());
    END TRY
    BEGIN CATCH
        SET @err_msg = ERROR_MESSAGE();

        INSERT INTO dbo.payrollregistry_refresh_errors_tbl
            (batch_id, payroll_year, src, err_source,
             err_msg, started_at, created_at)
        VALUES
            (@batch_id, @payroll_year, @src, @proc_name,
             LEFT(ISNULL(@err_msg, N'Unknown error'), 4000),
             @started_at, SYSDATETIME());
    END CATCH

    -- =========================================================
    -- Step 2 : sp_refresh_staging_vw_payrollregistry_info3_HRIS_ACT_tbl
    -- Runs even if step 1 failed so the UI gets a notif per proc.
    -- =========================================================
    SET @proc_name  = N'sp_refresh_staging_vw_payrollregistry_info3_HRIS_ACT_tbl';
    SET @started_at = SYSDATETIME();

    BEGIN TRY
        EXEC dbo.sp_refresh_staging_vw_payrollregistry_info3_HRIS_ACT_tbl;

        INSERT INTO dbo.payrollregistry_refresh_success_tbl
            (batch_id, payroll_year, src, err_source,
             result_msg, started_at, finished_at)
        VALUES
            (@batch_id, @payroll_year, @src, @proc_name,
             @proc_name + N' completed successfully.',
             @started_at, SYSDATETIME());
    END TRY
    BEGIN CATCH
        SET @err_msg = ERROR_MESSAGE();

        INSERT INTO dbo.payrollregistry_refresh_errors_tbl
            (batch_id, payroll_year, src, err_source,
             err_msg, started_at, created_at)
        VALUES
            (@batch_id, @payroll_year, @src, @proc_name,
             LEFT(ISNULL(@err_msg, N'Unknown error'), 4000),
             @started_at, SYSDATETIME());
    END CATCH
END
GO

-- ------------------------------------------------------------
-- 3) Per-procedure status for the latest batch (UI polling)
--
--    Returns one row per expected procedure with a status of
--    PENDING | SUCCESS | ERROR so the UI can draw spinner/check.
-- ------------------------------------------------------------
CREATE OR ALTER PROCEDURE dbo.sp_get_remittance_info_refresh_status
    @p_payroll_year VARCHAR(4)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @src       VARCHAR(50) = 'remittance_info_refresh';
    DECLARE @batch_id  UNIQUEIDENTIFIER;

    -- Latest batch_id for this year + src
    SELECT TOP 1 @batch_id = batch_id
    FROM (
        SELECT batch_id, started_at
        FROM dbo.payrollregistry_refresh_success_tbl
        WHERE src = @src AND payroll_year = @p_payroll_year

        UNION ALL

        SELECT batch_id, started_at
        FROM dbo.payrollregistry_refresh_errors_tbl
        WHERE src = @src AND payroll_year = @p_payroll_year
    ) X
    ORDER BY started_at DESC;

    -- Expected procedures (fixed list)
    ;WITH expected AS
    (
        SELECT 1 AS step_order,
               N'sp_refresh_staging_payrollregistry_info_HRIS_ACT_tbl' AS proc_name
        UNION ALL
        SELECT 2,
               N'sp_refresh_staging_vw_payrollregistry_info3_HRIS_ACT_tbl'
    )
    SELECT
        e.step_order,
        e.proc_name,
        CASE
            WHEN er.batch_id IS NOT NULL THEN 'ERROR'
            WHEN s.batch_id  IS NOT NULL THEN 'SUCCESS'
            ELSE 'PENDING'
        END AS status,
        COALESCE(s.started_at,  er.started_at)   AS started_at,
        COALESCE(s.finished_at, er.created_at)   AS finished_at,
        er.err_msg
    FROM expected e
    LEFT JOIN dbo.payrollregistry_refresh_success_tbl s
           ON s.batch_id   = @batch_id
          AND s.src        = @src
          AND s.err_source = e.proc_name
    LEFT JOIN dbo.payrollregistry_refresh_errors_tbl er
           ON er.batch_id   = @batch_id
          AND er.src        = @src
          AND er.err_source = e.proc_name
    ORDER BY e.step_order;
END
GO

-- ============================================================
-- JOB CREATION  (run against msdb -- one-time setup)
-- ============================================================
-- USE [msdb];
-- GO
-- EXEC msdb.dbo.sp_add_job
--      @job_name = N'JOB_RefreshRemittanceInfo';
--
-- EXEC msdb.dbo.sp_add_jobstep
--      @job_name      = N'JOB_RefreshRemittanceInfo',
--      @step_name     = N'Run staging refresh wrapper',
--      @subsystem     = N'TSQL',
--      @database_name = N'HRIS_ACT',
--      @command       = N'EXEC dbo.sp_run_remittance_info_refresh;';
--
-- EXEC msdb.dbo.sp_add_jobserver
--      @job_name = N'JOB_RefreshRemittanceInfo';
-- GO
