//**********************************************************************************
// PROJECT NAME     :   HRIS - eComval
// VERSION/RELEASE  :   HRIS Release #1
// PURPOSE          :   Code Behind for Remittance Auto Generation
//**********************************************************************************
// REVISION HISTORY
//**********************************************************************************
// AUTHOR                    DATE            PURPOSE
//----------------------------------------------------------------------------------
// Joseph M. Tombo Jr       10/18/2019      Code Creation
//**********************************************************************************
using HRIS_ePAccount.Models;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.Mvc;

namespace HRIS_ePAccount.Controllers
{
    public class cRemitAutoGenController : Controller
    {
        // GET: cRemitAutoGen
        
        HRIS_ACTEntities db_pacco = new HRIS_ACTEntities();
        string constring = System.Configuration.ConfigurationManager.AppSettings["connetionString_act"];

        public ActionResult Index()
        {
            //User ID validation, redirection to login when session user id is not set
            if (Session["user_id"] == null || Session["user_id"].ToString() == "" )
            {
                return RedirectToAction("Index", "Login");
            }
            return View();
        }

        //*********************************************************************//
        // Created By : JMTJR - Created Date : 10/19/2019
        // Description : Initialized during PageLoad
        //*********************************************************************//
        public ActionResult initializeData(string par_empType)
        {
            var empType = db_pacco.sp_employmenttypes_tbl_list4().ToList();
            var sp_remittance = db_pacco.sp_remittancetype_tbl_list(par_empType).ToList();
            return Json(new { sp_remittance, empType}, JsonRequestBehavior.AllowGet);
        }

        //*********************************************************************//
        // Created By : JMTJR - Created Date : 10/19/2019
        // Description : Occure when selected employment type change
        //*********************************************************************//
        public ActionResult SelectedEmploymentType_Change(string par_empType)
        {
            var sp_remittance = db_pacco.sp_remittancetype_tbl_list(par_empType).ToList();
            return Json(new { sp_remittance }, JsonRequestBehavior.AllowGet);
        }


        //*********************************************************************//
        // Created By : JMTJR - Created Date : 10/19/2019
        // Description : This will occure and perform the stored procedure that 
        //               generate the remittance by each filter...
        //*********************************************************************//
        //public ActionResult GenerateRemittance(string par_year,string par_month, string par_empType,string par_remittance_type,int par_batch_nbr)
        //{
        //    db_pacco.Database.CommandTimeout = int.MaxValue;
        //    var generation_result = db_pacco.sp_generate_remittance(par_year,par_month,par_empType,par_remittance_type,Session["user_id"].ToString(),par_batch_nbr).ToList();

        //    return Json(new { generation_result }, JsonRequestBehavior.AllowGet);
        //}
        public ActionResult GenerateRemittance(string par_year, string par_month, string par_empType, string par_remittance_type, int par_batch_nbr)
        {
            db_pacco.Database.CommandTimeout = int.MaxValue;

            try
            {
                int unstage = GetUnstageCount(par_year);
                if (unstage != 0)
                {
                    return Json(new
                    {
                        generation_result = new[]
                        {
                            new
                            {
                                result_value = "0",
                                result_value_descr = "Remittance Ledger Not Generated: There are "
                                    + unstage
                                    + " unstaged payroll record(s). Please refresh the registry first."
                            }
                        }
                    }, JsonRequestBehavior.AllowGet);
                }
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    generation_result = new[]
                    {
                        new
                        {
                            result_value = "N",
                            result_value_descr = "Remittance Ledger Not Generated: Unable to validate the unstaged payroll count. "
                                + ex.Message
                        }
                    }
                }, JsonRequestBehavior.AllowGet);
            }

            string userId = Session["user_id"].ToString();
            string spName;

            // ---------------------------------------------------------------
            // Route to the correct stored procedure based on remittance type.
            // This replaces the wrapper proc sp_generate_remittance which used
            // INSERT INTO @result_tbl EXEC ... (caused Msg 3930 & Msg 8623).
            // Calling the inner procs directly avoids the implicit transaction
            // created by INSERT...EXEC.
            // ---------------------------------------------------------------
            switch (par_remittance_type)
            {
                case "01": // GSIS Premiums and Loans
                    spName = "sp_generate_remittance_GSIS";
                    break;

                case "02": // HDMF Premiums
                case "03": // HDMF Multi Purpose Loan
                case "04": // HDMF Calamity
                case "05": // HDMF MP2
                case "06": // HDMF Housing
                    spName = "sp_generate_remittance_HDMF";
                    break;

                case "07": // PHIC Premiums
                    spName = "sp_generate_remittance_PHIC";
                    break;

                case "08": // SSS Premiums
                    spName = "sp_generate_remittance_SSS";
                    break;

                case "09": // One Network Bank
                case "10": // Nico Loan
                case "11": // CCMPC
                case "12": // Phil-Am Life
                case "13": // NHMFC
                case "17": // Tagum Coop
                case "18": // JO Uniform
                case "19": // Medical Allowance
                case "20": // Mortuary
                    spName = "sp_generate_remittance_OTHERS";
                    break;

                case "14": // TAX Remittances
                    if (par_empType == "NE")
                        spName = "sp_generate_remittance_TAX_NE";
                    else if (par_empType == "PR" || par_empType == "PC")
                        spName = "sp_generate_remittance_rc_phicshare_TAX";
                    else
                        spName = "sp_generate_remittance_TAX";
                    break;

                case "15": // CNA Remittances
                    spName = "sp_generate_remittance_CNA";
                    break;

                case "16": // LBP Remittances
                    spName = "sp_generate_remittance_LBP";
                    break;

                default:
                    return Json(new
                    {
                        generation_result = new[]
                        {
                    new { result_value = "X", result_value_descr = "Invalid Remittance Type Code: " + par_remittance_type }
                }
                    }, JsonRequestBehavior.AllowGet);
            }

            try
            {
                // ---------------------------------------------------------------
                // Call the stored procedure directly using SqlQuery.
                // No wrapper proc = no INSERT...EXEC = no implicit transaction.
                //
                // SSS (08) and LBP (16) require the extra @p_batch_nbr parameter.
                // All others use the standard 5-parameter signature.
                // ---------------------------------------------------------------
                List<RemittanceResult> generation_result;

                if (par_remittance_type == "08" || par_remittance_type == "16")
                {
                    generation_result = db_pacco.Database.SqlQuery<RemittanceResult>(
                        "EXEC " + spName + " @p_remittance_year, @p_remittance_month, @p_employment_type, @p_remittancetype_code, @p_user_id_created_by, @p_batch_nbr",
                        new SqlParameter("@p_remittance_year", par_year),
                        new SqlParameter("@p_remittance_month", par_month),
                        new SqlParameter("@p_employment_type", par_empType),
                        new SqlParameter("@p_remittancetype_code", par_remittance_type),
                        new SqlParameter("@p_user_id_created_by", userId),
                        new SqlParameter("@p_batch_nbr", par_batch_nbr)
                    ).ToList();
                }
                else
                {
                    generation_result = db_pacco.Database.SqlQuery<RemittanceResult>(
                        "EXEC " + spName + " @p_remittance_year, @p_remittance_month, @p_employment_type, @p_remittancetype_code, @p_user_id_created_by",
                        new SqlParameter("@p_remittance_year", par_year),
                        new SqlParameter("@p_remittance_month", par_month),
                        new SqlParameter("@p_employment_type", par_empType),
                        new SqlParameter("@p_remittancetype_code", par_remittance_type),
                        new SqlParameter("@p_user_id_created_by", userId)
                    ).ToList();
                }

                return Json(new { generation_result }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                var generation_result = new[]
                {
            new { result_value = "N", result_value_descr = "Remittance Ledger Not Generated: " + ex.Message }
        };
                return Json(new { generation_result }, JsonRequestBehavior.AllowGet);
            }
        }

        // ---------------------------------------------------------------
        // Model class to map the stored procedure result set.
        // All inner procs return: result_value VARCHAR(1), result_value_descr VARCHAR(255)
        // ---------------------------------------------------------------
        public class RemittanceResult
        {
            public string result_value { get; set; }
            public string result_value_descr { get; set; }
        }

        /*********************************************************************/
        // Created By : JRV - Created Date : 10/08/2020
        // Description : For MONTHLY TAX PRINTING
        //*********************************************************************//
        public ActionResult PrintBIRMonthly()
        {

            Session["history_page"] = Request.UrlReferrer.ToString();
            return Json(new { message = "success" }, JsonRequestBehavior.AllowGet);
        }



        private const string RemittanceRefreshJobName = "REMITTANCE_RefreshPayrollRegistry";
        private const string RemittanceRefreshSource = "remittance";

        // ============================================================
        // Remittance payroll-registry refresh
        //   Stores the selected year for src = 'remittance', then starts
        //   REMITTANCE_RefreshPayrollRegistry. Its SQL Agent steps refresh
        //   the permanent remittance staging tables, including
        //   staging_vw_payrollregistry_all_amounts_tbl.
        // ============================================================
        [HttpPost]
        public ActionResult StartRemittanceInfoRefresh(string payrollYear)
        {
            var userId = Convert.ToString(Session["user_id"]);
            int parsedPayrollYear;

            if (string.IsNullOrWhiteSpace(payrollYear)
                || payrollYear.Length != 4
                || !int.TryParse(payrollYear, out parsedPayrollYear))
            {
                return Json(new
                {
                    success = false,
                    is_running = false,
                    result_msg = "Invalid payroll year."
                });
            }

            try
            {
                // Do not replace the parameter row while the Agent job is
                // consuming it. This also handles refreshes started in another
                // browser session.
                var status = CheckRefreshStatus(payrollYear, RemittanceRefreshJobName);
                if (status.IsRunning)
                {
                    return Json(new
                    {
                        success = false,
                        is_running = true,
                        starttime = GetRemittanceRefreshRequestedAt(payrollYear),
                        result_msg = status.StatusMsg
                    });
                }

                DateTime requestedAt;
                using (var conn = new SqlConnection(constring))
                using (var cmd = new SqlCommand(@"
                    SET XACT_ABORT ON;
                    BEGIN TRANSACTION;

                    DELETE FROM dbo.payrollregistry_refresh_job_params
                    WHERE src = @src;

                    INSERT INTO dbo.payrollregistry_refresh_job_params
                        (payroll_year, requested_by, requested_at, src)
                    OUTPUT inserted.requested_at
                    VALUES (@year, @user, SYSDATETIME(), @src);

                    COMMIT TRANSACTION;", conn))
                {
                    cmd.CommandTimeout = 30;
                    cmd.Parameters.Add("@year", SqlDbType.VarChar, 4).Value = payrollYear;
                    cmd.Parameters.Add("@user", SqlDbType.VarChar, 50).Value =
                        string.IsNullOrWhiteSpace(userId) ? "WebUser" : userId;
                    cmd.Parameters.Add("@src", SqlDbType.VarChar, 50).Value =
                        RemittanceRefreshSource;
                    conn.Open();
                    requestedAt = Convert.ToDateTime(cmd.ExecuteScalar());
                }

                using (var conn = new SqlConnection(constring))
                using (var cmd = new SqlCommand("msdb.dbo.sp_start_job", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 30;
                    cmd.Parameters.Add("@job_name", SqlDbType.NVarChar, 128).Value =
                        RemittanceRefreshJobName;
                    conn.Open();
                    cmd.ExecuteNonQuery();
                }

                return Json(new
                {
                    success = true,
                    is_running = true,
                    starttime = requestedAt.ToString("yyyy-MM-dd HH:mm:ss"),
                    result_msg = "Remittance payroll-registry refresh started for year "
                                 + payrollYear + "."
                });
            }
            catch (SqlException ex) when (ex.Number == 14262)
            {
                return Json(new
                {
                    success = false,
                    is_running = false,
                    result_msg = "SQL Agent job '" + RemittanceRefreshJobName
                                 + "' does not exist on the server."
                });
            }
            catch (SqlException ex) when (ex.Number == 22022)
            {
                return Json(new
                {
                    success = false,
                    is_running = true,
                    starttime = GetRemittanceRefreshRequestedAt(payrollYear),
                    result_msg = "A remittance payroll-registry refresh is already running. "
                                 + "Please wait for it to finish."
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    is_running = false,
                    result_msg = "ERROR: " + ex.Message
                });
            }
        }


        [HttpGet]
        public ActionResult GetRemittanceInfoRefreshStatus(string payrollYear, string starttime)
        {
            DateTime startTime;
            int parsedPayrollYear;

            if (string.IsNullOrWhiteSpace(payrollYear)
                || payrollYear.Length != 4
                || !int.TryParse(payrollYear, out parsedPayrollYear)
                || !DateTime.TryParse(starttime, out startTime))
            {
                return Json(new
                {
                    success = false,
                    is_running = false,
                    result_msg = "Invalid payroll year or refresh start time."
                }, JsonRequestBehavior.AllowGet);
            }

            try
            {
                var status = CheckRefreshStatus(payrollYear, RemittanceRefreshJobName);
                var steps = new List<object>();
                using (var conn = new SqlConnection(constring))
                using (var cmd = new SqlCommand("dbo.sp_get_executing_procedure_dtl", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = int.MaxValue;
                    cmd.Parameters.Add("@database", SqlDbType.VarChar, 128).Value = "HRIS_ACT";
                    cmd.Parameters.Add("@start_time", SqlDbType.DateTime2).Value = startTime;
                    conn.Open();

                    using (var rdr = cmd.ExecuteReader())
                    {
                        while (rdr.Read())
                        {
                            steps.Add(new
                            {
                                status = rdr["state"],
                                procedure_name = rdr["procedure_name"].ToString(),
                                event_time = Convert.ToDateTime(rdr["event_time"]).ToString("yyyy-MM-dd HH:mm:ss"),
                            });
                        }
                    }
                }
                return Json(new
                {
                    success = true,
                    steps = steps,
                    is_running = status.IsRunning,
                }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    is_running = false,
                    result_msg = "ERROR: " + ex.Message
                }, JsonRequestBehavior.AllowGet);
            }
        }

        public ActionResult CheckUnmatch(string payrollYear)
        {
            try
            {
                var unmatch = new List<Unmatched>();

                using (var conn = new SqlConnection(constring))
                using (var cmd = new SqlCommand("dbo.sp_remittance_unmatched_registry_tohdr", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = int.MaxValue;
                    cmd.Parameters.Add("@payroll_year", SqlDbType.VarChar, 4).Value = payrollYear;

                    conn.Open();

                    using (var rdr = cmd.ExecuteReader())
                    {
                        while (rdr.Read())
                        {
                            unmatch.Add(new Unmatched
                            {
                                info = Convert.ToInt32(rdr["info"]),
                                info3 = Convert.ToInt32(rdr["info3"]),
                                has_unmatch = Convert.ToBoolean(rdr["has_unmatch"])
                            });
                        }
                    }
                }

                return Json(new
                {
                    success = true,
                    unmatch = unmatch
                }, JsonRequestBehavior.AllowGet);
            }
            catch (SqlException ex)
            {
                return Json(new
                {
                    success = false,
                    result_msg = "Database error: " + ex.Message
                });
            }
        }

        public ActionResult Check_hrpayroll_notin_staging(string payroll_year)
        {
            try
            {
                var unstage = new List<Unstage>();

                using (var conn = new SqlConnection(constring))
                using (var cmd = new SqlCommand("dbo.sp_remittance_check_hrpayroll_notin_staging", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = int.MaxValue;
                    cmd.Parameters.Add("@payroll_year", SqlDbType.VarChar, 4).Value = payroll_year;

                    conn.Open();

                    using (var rdr = cmd.ExecuteReader())
                    {
                        while (rdr.Read())
                        {
                            unstage.Add(new Unstage
                            {
                                info_hris = Convert.ToInt32(rdr["info_hris"]),
                                info3_hris = Convert.ToInt32(rdr["info3_hris"]),
                            });
                        }
                    }
                }

                return Json(new
                {
                    success = true,
                    unstage = unstage
                }, JsonRequestBehavior.AllowGet);
            }
            catch (SqlException ex)
            {
                return Json(new
                {
                    success = false,
                    result_msg = "Database error: " + ex.Message
                });

            }

           
        }

        public ActionResult GetRefreshLog(string src)
        {
            try
            {
                var rows = new System.Collections.Generic.List<object>();

                using (var conn = new SqlConnection(constring))
                using (var cmd = new SqlCommand("dbo.sp_get_latest_payrollregistry_refresh_log", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = 30;
                    cmd.Parameters.AddWithValue("@p_src", src);
                    conn.Open();

                    using (var rdr = cmd.ExecuteReader())
                    {
                        while (rdr.Read())
                        {
                            rows.Add(new
                            {
                                outcome = rdr["outcome"].ToString(),
                                id = rdr["id"].ToString(),
                                batch_id = rdr["batch_id"].ToString(),
                                payroll_year = rdr["payroll_year"].ToString(),
                                err_source = rdr["err_source"] == DBNull.Value ? "" : rdr["err_source"].ToString(),
                                message = rdr["message"].ToString(),
                                started_at = rdr["started_at"] == DBNull.Value ? "" : Convert.ToDateTime(rdr["started_at"]).ToString("yyyy-MM-dd HH:mm:ss"),
                                event_time = rdr["event_time"] == DBNull.Value ? "" : Convert.ToDateTime(rdr["event_time"]).ToString("yyyy-MM-dd HH:mm:ss"),
                                duration_seconds = rdr["duration_seconds"].ToString()
                            });
                        }
                    }
                }

                return Json(new { success = true, data = rows }, JsonRequestBehavior.AllowGet);
            }
            catch (Exception ex)
            {
                return Json(new { success = false, result_msg = ex.Message }, JsonRequestBehavior.AllowGet);
            }
        }


        private class Unmatched
        {
          
            public int info { get; set; }
            public int info3 { get; set; }
            public bool   has_unmatch { get; set; }
        }

        private class Unstage
        {

            public int info_hris { get; set; }
            public int info3_hris { get; set; }

        }

        private int GetUnstageCount(string payrollYear)
        {
            using (var conn = new SqlConnection(constring))
            using (var cmd = new SqlCommand("dbo.sp_remittance_check_hrpayroll_notin_staging", conn))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandTimeout = int.MaxValue;
                cmd.Parameters.Add("@payroll_year", SqlDbType.VarChar, 4).Value = payrollYear;

                conn.Open();

                using (var rdr = cmd.ExecuteReader())
                {
                    if (!rdr.Read())
                    {
                        throw new InvalidOperationException(
                            "The unstaged payroll validation returned no result.");
                    }

                    return Convert.ToInt32(rdr["info_hris"])
                        + Convert.ToInt32(rdr["info3_hris"]);
                }
            }
        }

        private RefreshStatus CheckRefreshStatus(string payrollYear,string jobname)
        {
            using (var conn = new SqlConnection(constring))
            using (var cmd = new SqlCommand("dbo.sp_check_jobexec_status", conn))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.CommandTimeout = int.MaxValue;
                cmd.Parameters.AddWithValue("@p_payroll_year", payrollYear);
                cmd.Parameters.AddWithValue("@p_job_name", jobname);

                conn.Open();


                using (var rdr = cmd.ExecuteReader())
                {
                    if (rdr.Read())
                    {
                        return new RefreshStatus
                        {
                            IsRunning = Convert.ToBoolean(rdr["is_running"]),
                            StatusMsg = rdr["status_msg"].ToString()
                        };
                    }
                }
            }

            return new RefreshStatus { IsRunning = false, StatusMsg = "Unknown" };
        }
        private class RefreshStatus
        {
            public bool IsRunning { get; set; }
            public string StatusMsg { get; set; }
        }

        private string GetRemittanceRefreshRequestedAt(string payrollYear)
        {
            using (var conn = new SqlConnection(constring))
            using (var cmd = new SqlCommand(@"
                SELECT TOP (1) requested_at
                FROM dbo.payrollregistry_refresh_job_params
                WHERE src = @src
                  AND payroll_year = @year
                ORDER BY requested_at DESC;", conn))
            {
                cmd.CommandTimeout = 30;
                cmd.Parameters.Add("@src", SqlDbType.VarChar, 50).Value =
                    RemittanceRefreshSource;
                cmd.Parameters.Add("@year", SqlDbType.VarChar, 4).Value = payrollYear;
                conn.Open();

                var requestedAt = cmd.ExecuteScalar();
                return requestedAt == null || requestedAt == DBNull.Value
                    ? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                    : Convert.ToDateTime(requestedAt).ToString("yyyy-MM-dd HH:mm:ss");
            }
        }

    }
   
}
