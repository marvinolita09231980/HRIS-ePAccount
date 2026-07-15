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



        // ============================================================
        // Remittance-Info refresh
        //   Runs the two staging refresh SPs in a separate SQL Agent
        //   job (JOB_RefreshRemittanceInfo) and logs each step to the
        //   existing success/error tables using src = 'remittance_info_refresh'.
        //   This is INDEPENDENT of btn_payroll_registry_refresh /
        //   JOB_RefreshPayrollRegistry on cJOTaxRate.
        // ============================================================
        [HttpPost]
        public ActionResult StartRemittanceInfoRefresh(string payrollYear,string src)
        {
            var userId = Session["user_id"].ToString();
            var starttime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            if (string.IsNullOrWhiteSpace(payrollYear) || payrollYear.Length != 4)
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
                using (var conn = new SqlConnection(constring))
                using (var cmd = new SqlCommand(@"
                    DELETE FROM dbo.payrollregistry_refresh_job_params where src = @src;
                    INSERT INTO dbo.payrollregistry_refresh_job_params
                        (payroll_year, requested_by, requested_at,src)
                    VALUES (@year, @user, SYSDATETIME(),@src);", conn))
                {
                    cmd.CommandTimeout = int.MaxValue;
                    cmd.Parameters.AddWithValue("@year", payrollYear);
                    cmd.Parameters.AddWithValue("@user",
                        string.IsNullOrWhiteSpace(userId) ? "WebUser" : userId);
                    cmd.Parameters.AddWithValue("@src", src);
                    conn.Open();
                    cmd.ExecuteNonQuery();
                }

                using (var conn = new SqlConnection(constring))
                using (var cmd = new SqlCommand("msdb.dbo.sp_start_job", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = int.MaxValue;
                    cmd.Parameters.AddWithValue("@job_name", "REMITTANCE_RefreshPayrollRegistry");
                    conn.Open();
                    cmd.ExecuteNonQuery();
                }

               
                return Json(new
                {
                    success = true,
                    is_running = true,
                    starttime = starttime,
                    result_msg = "Remittance-info refresh started for year " + payrollYear + "."
                });
            }
            catch (SqlException ex) when (ex.Number == 14262)
            {
                return Json(new
                {
                    success = false,
                    is_running = false,
                    starttime = starttime,
                    result_msg = "SQL Agent job 'JOB_RefreshRemittanceInfo' does not exist on the server."
                });
            }
            catch (SqlException ex) when (ex.Number == 22022)
            {
                return Json(new
                {
                    success = false,
                    is_running = true,
                    starttime = starttime,
                    result_msg = "A remittance-info refresh is already running. Please wait for it to finish."
                });
            }
            catch (Exception ex)
            {
                return Json(new
                {
                    success = false,
                    is_running = false,
                    starttime = starttime,
                    result_msg = "ERROR: " + ex.Message
                });
            }
        }

        [HttpGet]
        public ActionResult GetRemittanceInfoRefreshStatus(string payrollYear,string starttime)
        {
            DateTime start_time = DateTime.Parse(starttime);
            var dtbase = "HRIS_ACT";
            if (string.IsNullOrWhiteSpace(payrollYear))
            {
                return Json(new
                {
                    success = false,
                    is_running = false,
                    result_msg = "Invalid payroll year."
                }, JsonRequestBehavior.AllowGet);
            }
            var status = CheckRefreshStatus(payrollYear, "REMITTANCE_RefreshPayrollRegistry");

            try
            {
                var steps = new List<object>();
                using (var conn = new SqlConnection(constring))
                using (var cmd = new SqlCommand("dbo.sp_get_executing_procedure_dtl", conn))
                {
                    cmd.CommandType = CommandType.StoredProcedure;
                    cmd.CommandTimeout = int.MaxValue;
                    cmd.Parameters.AddWithValue("@database", dtbase);
                    cmd.Parameters.AddWithValue("@start_time", start_time);
                    conn.Open();

                    using (var rdr = cmd.ExecuteReader())
                    {
                        while (rdr.Read())
                        {
                            steps.Add(new
                            {
                                status      = rdr["state"],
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

    }
   
}                  