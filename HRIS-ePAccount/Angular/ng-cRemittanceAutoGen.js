/*
 * Script created By:       Joseph M.Tombo Jr.
 * Script created On:       10/18/2019
 * Purpose of this Script:  This is the main angular script for cRemittance Auto Generation
 *                          to bind our data from backend to object in the front end design
*/
ng_HRD_App.controller("cRemitAutoGen_ctrlr", function ($scope, $compile, $http, $filter, $interval, $timeout) {
    var s = $scope
    var h = $http

    s.year = []
    s.employment_type_data  = []
    s.remittance_type_data  = []
    s.ddl_employment_type   = ""
    s.ddl_remittance_type   = ""
    s.ddl_batch_nbr         = "S"
    s.batch_disabled = true;
    s.unstage = null;
    s.unstage_check_pending = true;
    var d = new Date();
    var n = d.getFullYear().toString();
    s.ddl_remittance_year   = n;
    s.ddl_remittance_month = (d.getMonth() + 1).toString();
    s.starttime = "";
    //Initialize Request to backend to get the data for employment type and remittance type

    var unstageCheckPromise = null;
    var queuedUnstageCheck = null;
    var unstageNotificationTimeout = null;

    s.unstageCheckNotification = {
        visible: false,
        status: null,
        message: null
    };

    function showUnstageCheckNotification(status, message, hideAfter) {
        if (unstageNotificationTimeout) {
            $timeout.cancel(unstageNotificationTimeout);
            unstageNotificationTimeout = null;
        }

        s.unstageCheckNotification.status = status;
        s.unstageCheckNotification.message = message;
        s.unstageCheckNotification.visible = true;

        if (hideAfter) {
            unstageNotificationTimeout = $timeout(function () {
                s.unstageCheckNotification.visible = false;
                unstageNotificationTimeout = null;
            }, hideAfter);
        }
    }

    s.check_hrpayroll_notin_staging = function (year, background) {
        if (unstageCheckPromise) {
            if (!background) {
                queuedUnstageCheck = {
                    year: year,
                    background: false
                };
            }
            return unstageCheckPromise;
        }

        showUnstageCheckNotification('running', 'Checking payroll staging...');

        if (!background) {
            s.unstage_check_pending = true;
            s.unstage = null;
        }

        unstageCheckPromise = h.post('../cRemitAutoGen/Check_hrpayroll_notin_staging', {
            payroll_year: year
        })
            .then(function (resp) {
                if (resp.data.success && resp.data.unstage.length > 0) {
                    var d = resp.data.unstage[0];
                    s.unstage = d.info_hris + d.info3_hris;
                }

                if (resp.data.success) {
                    showUnstageCheckNotification('success', 'Payroll staging check completed.', 2500);
                }
                else {
                    showUnstageCheckNotification('error', 'Payroll staging check failed.', 5000);
                }

                if (!background) {
                    s.unstage_check_pending = false;
                }

            })
            .catch(function () {
                showUnstageCheckNotification('error', 'Payroll staging check failed.', 5000);

                if (!background) {
                    s.unstage_check_pending = false;
                }
                console.log("error")
            })
            .finally(function () {
                unstageCheckPromise = null;

                if (queuedUnstageCheck) {
                    var nextCheck = queuedUnstageCheck;
                    queuedUnstageCheck = null;
                    s.check_hrpayroll_notin_staging(nextCheck.year, nextCheck.background);
                }
            });

        return unstageCheckPromise;
    }
    s.$on('$destroy', function () {
        if (unstageNotificationTimeout) {
            $timeout.cancel(unstageNotificationTimeout);
            unstageNotificationTimeout = null;
        }

        queuedUnstageCheck = null;
    });

    function init()
    {
        RetrieveYear();
        

        //Initialize and request backend data...
        //Initialize and request backend data...
        h.post("../cRemitAutoGen/initializeData", { par_empType: s.ddl_employment_type }).then(function (d) {
            s.employment_type_data = d.data.empType;
            s.remittance_type_data = d.data.sp_remittance;
            
            s.check_hrpayroll_notin_staging(s.ddl_remittance_year);
        });
        
    } 


    init()

    //**************************************//
    //***Select-Employment-Type-DropDown****//
    //**************************************// 
    function RetrieveYear()
    {
        var currentYear = new Date().getFullYear();
        
        var prev_year = currentYear - 5;
        for (var i = 1; i <= 8; i++) {
            var data = { "year": prev_year }
            s.year.push(data)
            prev_year++;
        }
    }

    //**************************************//
    //***Select-Employment-Type-DropDown****//
    //**************************************// 
    s.SelectedEmploymentType_Change = function (empType)
    {
        if (empType) {
            s.check_hrpayroll_notin_staging(s.ddl_remittance_year);
        }

        h.post("../cRemitAutoGen/SelectedEmploymentType_Change",
            {
               par_empType: empType
            }).then(function (d) {
                s.remittance_type_data = d.data.sp_remittance
            })
    }

    //**************************************//
    //***Select-Remittance-Type-DropDown****//
    //**************************************// 
    s.SelectedRemittanceType_Change = function (remittance_code) {
        ValidationResultColor("ALL", false);
        if (remittance_code == "08") {
            s.batch_disabled = false;
        }
        else {
            s.ddl_batch_nbr = "S";
            s.batch_disabled = true;
        }
    }

    // //**************************************//
    // //***Select-Remittance-Type-DropDown****//
    // //**************************************// 
    // s.SelectedRemittanceType_Change = function (remittance_code) {
    //     var param_year = $("#ddl_remittance_year").val();

    //     s.checkUnmatch().then(function (r) {

    //         if (r.blocked) {

    //             swal({
    //                 title: "Refresh Registry Required",
    //                 text: "You need to Refresh Registry. There are unmatched payroll registry record(s) for year " + param_year + ".",
    //                 icon: "warning",
    //                 buttons: {
    //                     confirm: {
    //                         text: "OK",
    //                         className: "btn-warning"
    //                     }
    //                 }
    //             });

    //             return;
    //         }
    //         else {

    //             ValidationResultColor("ALL", false);

    //             if (remittance_code == "08") {
    //                 s.batch_disabled = false;
    //             }
    //             else {
    //                 s.ddl_batch_nbr = "S";
    //                 s.batch_disabled = true;
    //             }
    //         }
    //     });
    // }

     //**************************************************************//
    //***Occure when btn_generate_remittance is click by the user***//
   //**************************************************************// 
    function showUnstagedPayrollNotice() {
        s.check_hrpayroll_notin_staging(s.ddl_remittance_year, true);

        var unstageCount = Number(s.unstage);
        var recordLabel = unstageCount === 1 ? "payroll record is" : "payroll records are";

        swal({
            title: "Registry Refresh Required",
            text: unstageCount + " unstaged " + recordLabel + " preventing remittance generation for "
                + s.ddl_remittance_year + ".\n\nSelect Refresh Registry and wait for it to finish. "
                + "The system will automatically verify the records when the refresh is complete.",
            icon: "warning",
            className: "remit-generation-alert",
            buttons: {
                cancel: {
                    text: "Close",
                    visible: true,
                    className: "remit-swal-secondary"
                },
                confirm: {
                    text: "Refresh Registry",
                    className: "remit-swal-primary"
                }
            },
            closeOnClickOutside: false
        }).then(function (refreshNow) {
            if (refreshNow) {
                s.btn_remittance_registry_refresh();
            }
        });
    }

    s.btn_generate_remittance_click = function ()
    {
        if (s.unstage_check_pending || s.unstage === null) {
            swal({
                title: "Registry Status Unavailable",
                text: "The system cannot safely verify the unstaged payroll count. Retry the status check before generating remittance.",
                icon: "warning",
                className: "remit-generation-alert",
                button: {
                    text: "OK",
                    className: "remit-swal-primary"
                }
            });
            return;
        }

        if (Number(s.unstage) !== 0) {
            showUnstagedPayrollNotice();
            return;
        }

        if (ValidateFields()) {
            $("#modal_generating_remittance").modal();


            if (s.ddl_remittance_type == '14')
            {
                if (s.ddl_employment_type == "RC")
                {
                    h.post("../cRemitAutoGen/PrintBIRMonthly").then(function (d) {
                        if (d.data.message == "success") {
                            var controller = "Reports"
                            var action = "Index"
                            var ReportName = "CrystalReport"
                            var SaveName = "Crystal_Report"
                            var ReportType = "inline"
                            var ReportPath = "~/Reports/cryRemittanceBIR/cryRemittanceBIR.rpt"
                            var sp = "sp_calculate_monthly_income_all_rep"
                            var parameters = "par_payroll_year," + s.ddl_remittance_year + ",par_payroll_month," + s.ddl_remittance_month + ",par_employment_type," + s.ddl_employment_type


                            location.href = "../" + controller + "/" + action + "?ReportName=" + ReportName
                                + "&SaveName=" + SaveName
                                + "&ReportType=" + ReportType
                                + "&ReportPath=" + ReportPath
                                + "&Sp=" + sp + "," + parameters
                        }

                    })
                }
                else
                {
                    console.log(s.ddl_remittance_year, s.ddl_remittance_month, s.ddl_employment_type, s.ddl_remittance_type, s.ddl_batch_nbr)
                    setTimeout(function () {
                        h.post("../cRemitAutoGen/GenerateRemittance",
                            {
                                par_year: s.ddl_remittance_year,
                                par_month: s.ddl_remittance_month,
                                par_empType: s.ddl_employment_type,
                                par_remittance_type: s.ddl_remittance_type,
                                par_batch_nbr: s.ddl_batch_nbr == "S" ? 0 : s.ddl_batch_nbr
                            }).then(function (d) {
                                $("#modal_generating_remittance").modal('hide');


                                var icon_display = "";
                                switch (d.data.generation_result[0].result_value) {
                                    case "0":
                                        icon_display = "warning";
                                        break;
                                    case "Y":
                                        icon_display = "success";
                                        break;
                                    case "N":
                                        icon_display = "error";
                                        break;

                                }
                                swal(d.data.generation_result[0].result_value_descr, "Generation Message", icon_display);
                            })
                    }, 1500);
                }
                
                
            }
            else
            {
                setTimeout(function () {
                h.post("../cRemitAutoGen/GenerateRemittance",
                    {
                        par_year: s.ddl_remittance_year,
                        par_month: s.ddl_remittance_month,
                        par_empType: s.ddl_employment_type,
                        par_remittance_type: s.ddl_remittance_type,
                        par_batch_nbr: s.ddl_batch_nbr == "S" ? 0 : s.ddl_batch_nbr
                    }).then(function (d) {
                        $("#modal_generating_remittance").modal('hide');


                        var icon_display = "";
                        switch (d.data.generation_result[0].result_value) {
                            case "0":
                                icon_display = "warning";
                                break;
                            case "Y":
                                icon_display = "success";
                                break;
                            case "N":
                                icon_display = "error";
                                break;

                        }
                        swal(d.data.generation_result[0].result_value_descr, "Generation Message", icon_display);
                    })
            }, 1500);

        }
        }
        
    }

    // ============================================================
    // Registry refresh — fires SQL Agent job
    // REMITTANCE_RefreshPayrollRegistry. Its job steps refresh the permanent
    // remittance staging tables, including the all-amounts staging table.
    // ============================================================
    s.refreshRunning = false;
    // Popover visibility is intentionally decoupled from `refreshRunning` and
    // from the per-step status. It's only opened when the user clicks the
    // refresh button (or re-clicks it to peek at progress) and only closed
    // when the user clicks the X. This way an early empty poll response —
    // where the status table doesn't have rows yet — can't collapse the
    // popover while the job is still working in the background.
    s.refreshPopoverOpen = false;
    s.remitRefreshSteps = [];

    s.hideRefreshPopover = function () {
        s.refreshPopoverOpen = false;
    };

    s.btn_remittance_registry_refresh = function () {
        // If a refresh is already in progress, the button just re-reveals
        // the progress popover (in case the user previously X'd it out).
        // Do NOT kick off a new run while one is still going.
        if (s.refreshRunning) {
            s.refreshPopoverOpen = true;
            return;
        }



        var param_year = $("#ddl_remittance_year").val();
        if (!param_year) {
            swal({ title: 'Year required', text: 'Please select a remittance year first.', type: 'warning' });
            return;
        }

        s.refreshRunning = true;
        s.refreshPopoverOpen = true;
        s.remitRefreshSteps = [{
            status: 'RUNNING',
            procedure_name: 'staging_vw_payrollregistry_all_amounts_tbl'
        }];

        $http.post('/cRemitAutoGen/StartRemittanceInfoRefresh', {
            payrollYear: param_year
        }).then(function (resp) {
            if (resp.data.success) {
                s.refreshRunning = true;
                s.refreshPopoverOpen = true;
                s.starttime = resp.data.starttime;
                console.log(s.starttime);
                startRegistryRefreshPolling(param_year, resp.data.starttime);
               
            } else if (resp.data.is_running) {
                // Server says a refresh is already in progress (e.g. started in
                // a previous session/tab). Attach to it: open the progress
                // popover and start polling instead of bailing with an error.
                s.starttime = resp.data.starttime;
                console.log(s.starttime);
                s.refreshRunning = true;
                s.refreshPopoverOpen = true;
                toastr.info(resp.data.result_msg || 'A remittance payroll-registry refresh is already running.');
                startRegistryRefreshPolling(param_year, s.starttime);
            } else {
                // Hard failure (job missing, exception, etc) — close the
                // popover so we don't show a misleading empty progress panel.
                console.log(resp.data.is_running)
                s.refreshRunning = false;
                s.refreshPopoverOpen = false;
                swal({
                    title: 'Refresh Failed',
                    text: resp.data.result_msg || 'An unexpected error occurred.',
                    type: 'error',
                    confirmButtonColor: '#d9534f',
                    confirmButtonText: 'OK'
                });
            }
        }, function () {
            s.refreshRunning = false;
            s.refreshPopoverOpen = false;
            swal({
                title: 'Refresh Failed',
                text: 'Unable to start the remittance payroll-registry refresh.',
                type: 'error',
                confirmButtonColor: '#d9534f',
                confirmButtonText: 'OK'
            });
        });
    };

    s.checkUnmatch = function () {

        var param_year = $("#ddl_remittance_year").val();

        return $http.post('/cRemitAutoGen/CheckUnmatch', {
            payrollYear: param_year
        })
            .then(function (res) {

                if (res.data.success) {

                    var retdata = res.data.unmatch[0].has_unmatch;

                    if (retdata) {
                        return {
                            blocked: true,
                            count: res.data.unmatch.length
                        };
                    }
                    else {
                        return {
                            blocked: false,
                            count: 0
                        };
                    }
                }

                return {
                    blocked: false,
                    count: 0
                };

            }, function () {

                return {
                    blocked: false,
                    count: 0
                };
            });
    }

    function startRegistryRefreshPolling(year,starttime) {
        if (s.remitPollPromise) {
            $interval.cancel(s.remitPollPromise);
        }
        var statusUrl = '/cRemitAutoGen/GetRemittanceInfoRefreshStatus?payrollYear='
            + encodeURIComponent(year)
            + '&starttime='
            + encodeURIComponent(starttime);

        s.remitPollPromise = $interval(function () {
            $http.get(statusUrl)
                .then(function (resp) {
                    if (!resp.data.success) {
                        $interval.cancel(s.remitPollPromise);
                        s.refreshRunning = false;
                        toastr.error('REMITTANCE_RefreshPayrollRegistry job failed: ' + (resp.data.result_msg || 'Unknown error'));
                        return;
                    }
                    var runningcount = 0;
                        
                    s.remitRefreshSteps = resp.data.steps

                    console.log(s.remitRefreshSteps)

                    if (resp.data.is_running) {
                        s.refreshPopoverOpen = true
                    }
                    else {
                        $interval.cancel(s.remitPollPromise);
                        if (resp.data.success) {
                            toastr.success('REMITTANCE_RefreshPayrollRegistry job completed successfully.');
                        }
                        s.remitPollPromise = null;
                        s.refreshRunning = false;
                        if (s.showRefreshLog) {
                            s.loadRefreshLog();
                        }
                        s.check_hrpayroll_notin_staging(year);
                       

                    }

                }, function () {
                    $interval.cancel(s.remitPollPromise);
                    s.refreshRunning = false;
                });
        }, 3000);
    }

    s.showRefreshLog = false;
    s.refreshLogData = [];
    s.refreshLogLoading = false;

    s.toggleRefreshLog = function () {
        s.showRefreshLog = !s.showRefreshLog;
       
        if (s.showRefreshLog) {
            s.loadRefreshLog(s.showRefreshLog);
        }
    };

    s.loadRefreshLog = function () {
        s.refreshLogLoading = true;
        // The REMITTANCE_RefreshPayrollRegistry job records its detailed
        // row-count/error output under this source in the shared refresh log.
        var src = 'staging_vw_payrollregistry_all_amounts_tbl';
        $http.get('../cRemitAutoGen/GetRefreshLog?src=' + src)
            .then(function (resp) {
                s.refreshLogData = resp.data.success ? resp.data.data : [];
                s.refreshLogLoading = false;
            })
            .catch(function () {
                s.refreshLogData = [];
                s.refreshLogLoading = false;
            });
    };

    

     //***********************************************************//
    //***Field validation everytime generation button is click***//
   //***********************************************************// 
    function ValidateFields()
    {
        var return_val = true;
        ValidationResultColor("ALL", false);

        if (s.ddl_remittance_year == "")
        {
            ValidationResultColor("ddl_remittance_year", true);
            return_val = false;
        }

        if (s.ddl_remittance_month == "")
        {
            ValidationResultColor("ddl_remittance_month", true);
            return_val = false;
        }

        if (s.ddl_employment_type == "") {
            ValidationResultColor("ddl_employment_type", true);
            return_val = false;
        }
        
        if (s.ddl_remittance_type == "")
        {
            ValidationResultColor("ddl_remittance_type", true);
            return_val = false;
        }

        if (s.ddl_remittance_type == "08" && s.ddl_batch_nbr == "S")
        {
            ValidationResultColor("ddl_batch_nbr", true);
            return_val = false;
        }
        return return_val;
    }

    //***********************************************************//
    //***Field validation everytime generation button is click***//
    //***********************************************************// 
    function ValidationResultColor(par_object_id,par_v_result)
    {
        if (par_v_result)
        {
            //Add class to the obect that need to focus as a required..
            
            $("#" + par_object_id).addClass("required");
            $("#lbl_" + par_object_id+"_req").text("Required Field");
        }
        else
        {
            //remove of refresh the object form being required
            $("#ddl_remittance_month").removeClass("required");
            $("#lbl_ddl_remittance_month_req").text("");

            $("#ddl_remittance_year").removeClass("required");
            $("#lbl_ddl_remittance_year_req").text("");

            $("#ddl_employment_type").removeClass("required");
            $("#lbl_ddl_employment_type_req").text("");

            $("#ddl_remittance_type").removeClass("required");
            $("#lbl_ddl_remittance_type_req").text("");

            $("#ddl_batch_nbr").removeClass("required");
            $("#lbl_ddl_batch_nbr_req").text("");
        }
    }
});
