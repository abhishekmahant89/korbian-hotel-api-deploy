namespace MyApi.Services;

public static class DeveloperPortal
{
    public const string DeveloperPortalHtml = @"<!DOCTYPE html>
<html lang=""en"">
<head>
    <meta charset=""UTF-8"">
    <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
    <title>🛡️ Mahant POS - License &amp; Diagnostics Hub</title>
    <style>
        :root {
            --bg-dark: #0B0F19;
            --bg-card: #151D2F;
            --border-color: #243049;
            --text-main: #F1F5F9;
            --text-muted: #94A3B8;
            --accent-cyan: #38BDF8;
            --accent-green: #10B981;
            --accent-amber: #F59E0B;
            --accent-red: #EF4444;
            --accent-purple: #A855F7;
        }

        * { box-sizing: border-box; margin: 0; padding: 0; font-family: 'Inter', -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif; }
        body { background-color: var(--bg-dark); color: var(--text-main); padding: 24px 32px; min-height: 100vh; }

        /* Top Header */
        .header { display: flex; justify-content: space-between; align-items: center; margin-bottom: 24px; padding-bottom: 16px; border-bottom: 1px solid var(--border-color); }
        .header-title h1 { font-size: 24px; font-weight: 800; color: white; display: flex; align-items: center; gap: 10px; }
        .header-title p { font-size: 13px; color: var(--text-muted); margin-top: 4px; }
        .dev-badge {
            background: linear-gradient(135deg, rgba(56, 189, 248, 0.15), rgba(16, 185, 129, 0.15));
            border: 1px solid rgba(56, 189, 248, 0.3); border-radius: 12px; padding: 10px 18px;
            text-align: right; font-size: 12px; color: #E2E8F0; font-weight: 600;
        }
        .dev-badge small { display: block; color: var(--accent-cyan); font-weight: 400; margin-top: 2px; }

        /* KPI Cards Grid */
        .kpi-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: 16px; margin-bottom: 24px; }
        .kpi-card {
            background: var(--bg-card); border: 1px solid var(--border-color);
            border-radius: 14px; padding: 16px 18px; position: relative; overflow: hidden;
            box-shadow: 0 4px 14px rgba(0, 0, 0, 0.25);
        }
        .kpi-card::before { content: ''; position: absolute; top: 0; left: 0; right: 0; height: 3px; }
        .kpi-running::before { background: #10B981; }
        .kpi-installs::before { background: var(--accent-cyan); }
        .kpi-uninstalled::before { background: var(--accent-red); }
        .kpi-active::before { background: var(--accent-green); }
        .kpi-trial::before { background: var(--accent-amber); }
        .kpi-killed::before { background: #DC2626; }

        .kpi-title { font-size: 11px; font-weight: 700; color: var(--text-muted); text-transform: uppercase; letter-spacing: 0.5px; }
        .kpi-value { font-size: 30px; font-weight: 800; margin: 6px 0 2px 0; }
        .kpi-running .kpi-value { color: #10B981; }
        .kpi-installs .kpi-value { color: var(--accent-cyan); }
        .kpi-uninstalled .kpi-value { color: var(--accent-red); }
        .kpi-active .kpi-value { color: var(--accent-green); }
        .kpi-trial .kpi-value { color: var(--accent-amber); }
        .kpi-killed .kpi-value { color: #F87171; }

        /* Table container */
        .table-card {
            background: var(--bg-card); border: 1px solid var(--border-color);
            border-radius: 16px; padding: 22px; box-shadow: 0 10px 30px rgba(0, 0, 0, 0.3);
        }
        .toolbar { display: flex; justify-content: space-between; align-items: center; margin-bottom: 18px; gap: 12px; }
        .search-box {
            background: #0F172A; border: 1px solid var(--border-color); border-radius: 8px;
            padding: 10px 14px; color: white; width: 340px; font-size: 13px; outline: none;
        }
        .search-box:focus { border-color: var(--accent-cyan); }
        .btn-refresh {
            background: #1E293B; border: 1px solid #475569; color: white; padding: 9px 16px;
            border-radius: 8px; cursor: pointer; font-weight: 600; font-size: 13px; display: flex; align-items: center; gap: 6px;
        }
        .btn-refresh:hover { background: #334155; }

        table { width: 100%; border-collapse: collapse; font-size: 13px; }
        th { text-align: left; padding: 12px 14px; color: var(--text-muted); font-weight: 600; border-bottom: 1px solid var(--border-color); }
        td { padding: 14px; border-bottom: 1px solid #1E293B; vertical-align: middle; }
        tr:hover td { background-color: rgba(255, 255, 255, 0.02); }

        .client-info strong { display: block; font-size: 14px; color: white; cursor: pointer; }
        .client-info strong:hover { color: var(--accent-cyan); }
        .client-info span { font-size: 12px; color: var(--text-muted); }
        .machine-id { font-family: monospace; background: #0F172A; padding: 4px 8px; border-radius: 6px; font-size: 11.5px; color: #38BDF8; cursor: pointer; }

        .badge {
            display: inline-flex; align-items: center; gap: 5px; padding: 4px 10px; border-radius: 20px;
            font-size: 11px; font-weight: 700; text-transform: uppercase; cursor: pointer; transition: 0.15s;
        }
        .badge:hover { transform: scale(1.04); }
        .badge-active { background: rgba(16, 185, 129, 0.2); color: #34D399; border: 1px solid #10B981; }
        .badge-trial { background: rgba(245, 158, 11, 0.2); color: #FBBF24; border: 1px solid #F59E0B; }
        .badge-suspended { background: rgba(239, 68, 68, 0.2); color: #F87171; border: 1px solid #EF4444; }
        .badge-expired { background: rgba(148, 163, 184, 0.2); color: #CBD5E1; border: 1px solid #64748B; }

        .badge-running { background: rgba(16, 185, 129, 0.25); color: #34D399; border: 1px solid #10B981; }
        .badge-offline { background: rgba(100, 116, 139, 0.2); color: #94A3B8; border: 1px solid #475569; }
        .badge-installed { background: rgba(56, 189, 248, 0.15); color: #38BDF8; border: 1px solid rgba(56, 189, 248, 0.4); }
        .badge-uninstalled { background: rgba(239, 68, 68, 0.2); color: #F87171; border: 1px solid #EF4444; }

        .instance-pill {
            display: inline-block; background: #0F172A; border: 1px solid #334155;
            padding: 3px 8px; border-radius: 6px; font-size: 11px; color: #CBD5E1; margin: 3px 3px 0 0; cursor: pointer;
        }
        .instance-pill:hover { border-color: var(--accent-cyan); color: var(--accent-cyan); }

        .pulse-dot { width: 8px; height: 8px; border-radius: 50%; display: inline-block; }
        .dot-online { background-color: #10B981; box-shadow: 0 0 8px #10B981; }
        .dot-offline { background-color: #64748B; }

        /* Action buttons */
        .action-group { display: flex; gap: 6px; flex-wrap: wrap; }
        .btn-action {
            padding: 6px 11px; border-radius: 6px; font-size: 11px; font-weight: 700; cursor: pointer; border: none; transition: 0.15s;
        }
        .btn-act-details { background: linear-gradient(135deg, #0284C7, #0369A1); color: white; border: 1px solid #38BDF8; }
        .btn-act-details:hover { background: #0284C7; box-shadow: 0 0 10px rgba(56, 189, 248, 0.4); }
        .btn-act-activate { background: #059669; color: white; }
        .btn-act-activate:hover { background: #10B981; }
        .btn-act-trial { background: #D97706; color: white; }
        .btn-act-trial:hover { background: #F59E0B; }
        .btn-act-kill { background: #DC2626; color: white; }
        .btn-act-kill:hover { background: #EF4444; }
        .btn-act-msg { background: #4F46E5; color: white; }
        .btn-act-msg:hover { background: #6366F1; }
        .btn-act-key { background: #334155; color: #38BDF8; border: 1px solid #475569; }
        .btn-act-key:hover { background: #475569; }

        /* Large Modal for Full History & Diagnostics */
        .details-overlay {
            position: fixed; inset: 0; background: rgba(3, 7, 18, 0.85); backdrop-filter: blur(8px);
            display: none; justify-content: center; align-items: center; z-index: 1000; padding: 20px;
        }
        .details-modal {
            background: #111827; border: 1px solid #2B3954; border-radius: 18px;
            width: 1000px; max-width: 95vw; max-height: 92vh; display: flex; flex-direction: column;
            box-shadow: 0 25px 60px rgba(0, 0, 0, 0.8); overflow: hidden;
        }
        .details-header {
            padding: 20px 24px; background: #162032; border-bottom: 1px solid #243049;
            display: flex; justify-content: space-between; align-items: flex-start;
        }
        .details-title h2 { font-size: 20px; font-weight: 800; color: white; display: flex; align-items: center; gap: 8px; }
        .details-title p { font-size: 12.5px; color: var(--text-muted); margin-top: 4px; }
        .details-close { background: #1F2937; border: 1px solid #374151; color: #9CA3AF; font-size: 16px; border-radius: 8px; width: 34px; height: 34px; cursor: pointer; }
        .details-close:hover { background: #EF4444; color: white; border-color: #EF4444; }

        /* Overview Stat Banner inside Modal */
        .details-stats {
            display: grid; grid-template-columns: repeat(auto-fit, minmax(210px, 1fr)); gap: 12px;
            padding: 16px 24px; background: #0E1524; border-bottom: 1px solid #1E293B;
        }
        .stat-box { background: #162032; border: 1px solid #243049; border-radius: 10px; padding: 10px 14px; }
        .stat-box small { font-size: 11px; color: var(--text-muted); font-weight: 600; text-transform: uppercase; }
        .stat-box .val { font-size: 14px; font-weight: 700; color: white; margin-top: 3px; display: flex; align-items: center; gap: 6px; }

        /* Navigation Tabs */
        .tabs { display: flex; gap: 8px; padding: 12px 24px 0 24px; background: #162032; border-bottom: 1px solid #243049; }
        .tab-btn {
            background: transparent; border: none; color: #94A3B8; font-weight: 700; font-size: 13px;
            padding: 10px 16px; cursor: pointer; border-bottom: 3px solid transparent; transition: 0.15s;
        }
        .tab-btn:hover { color: white; }
        .tab-btn.active { color: var(--accent-cyan); border-bottom-color: var(--accent-cyan); background: rgba(56, 189, 248, 0.05); }

        .details-body { padding: 20px 24px; overflow-y: auto; flex: 1; }
        .tab-content { display: none; }
        .tab-content.active { display: block; }

        /* Mini Tables inside Modal */
        .sub-table { width: 100%; border-collapse: collapse; font-size: 12.5px; }
        .sub-table th { background: #162032; padding: 9px 12px; color: var(--text-muted); font-weight: 600; text-align: left; }
        .sub-table td { padding: 11px 12px; border-bottom: 1px solid #1E293B; vertical-align: middle; }
        .sub-table tr:hover td { background-color: rgba(255, 255, 255, 0.02); }

        /* Timeline Items */
        .timeline-list { list-style: none; position: relative; padding-left: 24px; }
        .timeline-list::before { content: ''; position: absolute; left: 7px; top: 8px; bottom: 8px; width: 2px; background: #334155; }
        .timeline-item { position: relative; margin-bottom: 18px; }
        .timeline-dot {
            position: absolute; left: -24px; top: 3px; width: 16px; height: 16px; border-radius: 50%;
            background: #0F172A; border: 2px solid var(--accent-cyan); display: flex; align-items: center; justify-content: center;
        }
        .timeline-time { font-size: 11px; color: var(--text-muted); }
        .timeline-title { font-size: 13px; font-weight: 700; color: white; margin-top: 1px; }
        .timeline-desc { font-size: 12px; color: #CBD5E1; margin-top: 2px; }

        /* Generic Action Modal */
        .modal-overlay {
            position: fixed; inset: 0; background: rgba(0, 0, 0, 0.75); display: none;
            justify-content: center; align-items: center; z-index: 1100;
        }
        .modal {
            background: var(--bg-card); border: 1px solid var(--border-color); border-radius: 14px;
            padding: 24px; width: 440px; box-shadow: 0 20px 40px rgba(0, 0, 0, 0.6);
        }
        .modal h3 { font-size: 18px; margin-bottom: 12px; color: #38BDF8; }
        .modal-input {
            width: 100%; background: #0F172A; border: 1px solid var(--border-color); border-radius: 8px;
            padding: 10px; color: white; font-size: 13px; margin: 10px 0 16px 0; outline: none;
        }
        .modal-buttons { display: flex; justify-content: flex-end; gap: 10px; }
        .btn-cancel { background: #334155; color: white; padding: 8px 14px; border-radius: 6px; border: none; cursor: pointer; }
        .btn-confirm { background: var(--accent-cyan); color: #0F172A; font-weight: 700; padding: 8px 14px; border-radius: 6px; border: none; cursor: pointer; }
    </style>
</head>
<body>

    <div class=""header"">
        <div class=""header-title"">
            <h1>🛡️ Mahant POS License &amp; Multi-Instance Diagnostics Hub</h1>
            <p>Developer Central Portal • Live Multi-Process Tracking • Installed / Uninstalled History • Data Sync &amp; Error Logs</p>
        </div>
        <div style=""display: flex; gap: 12px; align-items: center;"">
            <button onclick=""openMasterRecoveryModal()"" style=""background: #D97706; color: white; padding: 10px 16px; border-radius: 10px; font-weight: 700; font-size: 13px; display: flex; align-items: center; gap: 8px; cursor: pointer; border: none; box-shadow: 0 4px 14px rgba(217,119,6,0.35); transition: 0.15s;"">
                🔐 Master Recovery
            </button>
            <button onclick=""openResetHistoryModal()"" style=""background: #DC2626; color: white; padding: 10px 16px; border-radius: 10px; font-weight: 700; font-size: 13px; display: flex; align-items: center; gap: 8px; cursor: pointer; border: none; box-shadow: 0 4px 14px rgba(220,38,38,0.35); transition: 0.15s;"">
                🗑️ Reset History <span id=""resetHistoryBadge"" style=""font-size: 11px; background: rgba(0,0,0,0.3); padding: 2px 7px; border-radius: 8px;"">0</span>
            </button>
            <button onclick=""sendTestAndroidAlert()"" style=""background: #059669; color: white; padding: 10px 16px; border-radius: 10px; font-weight: 700; font-size: 13px; display: flex; align-items: center; gap: 8px; cursor: pointer; border: none; box-shadow: 0 4px 14px rgba(5,150,105,0.35); transition: 0.15s;"">
                📱 Test Android Alert
            </button>
            <div class=""dev-badge"">
                Developer: Abhishek Mahant
                <small>📞 +91 96918 83083 • www.abhishekmhant.in</small>
            </div>
        </div>
    </div>

    <!-- KPI Metrics -->
    <div class=""kpi-grid"">
        <div class=""kpi-card kpi-running"" style=""box-shadow: 0 0 16px rgba(16, 185, 129, 0.25); border-color: #059669;"">
            <div class=""kpi-title"" style=""color: #34D399;"">🟢 RUNNING POS (LIVE)</div>
            <div class=""kpi-value"" id=""kpiRunning"">0</div>
            <span style=""font-size: 12px; color: #34D399; font-weight: 600;"">Active POS Instances Open Right Now</span>
        </div>
        <div class=""kpi-card kpi-installs"">
            <div class=""kpi-title"">📦 Active Installations</div>
            <div class=""kpi-value"" id=""kpiInstalled"">0</div>
            <span style=""font-size: 12px; color: var(--text-muted);"">Currently Installed Machines</span>
        </div>
        <div class=""kpi-card kpi-uninstalled"">
            <div class=""kpi-title"">❌ Uninstalled Clients</div>
            <div class=""kpi-value"" id=""kpiUninstalled"">0</div>
            <span style=""font-size: 12px; color: #F87171;"">Machines that Uninstalled</span>
        </div>
        <div class=""kpi-card kpi-active"">
            <div class=""kpi-title"">Permanent Licensed</div>
            <div class=""kpi-value"" id=""kpiActive"">0</div>
            <span style=""font-size: 12px; color: #34D399;"">Fully Activated POS</span>
        </div>
        <div class=""kpi-card kpi-trial"">
            <div class=""kpi-title"">Trial Mode</div>
            <div class=""kpi-value"" id=""kpiTrial"">0</div>
            <span style=""font-size: 12px; color: #FBBF24;"">Testing Period (15 Days)</span>
        </div>
        <div class=""kpi-card kpi-killed"">
            <div class=""kpi-title"">Suspended / Killed</div>
            <div class=""kpi-value"" id=""kpiSuspended"">0</div>
            <span style=""font-size: 12px; color: #F87171;"">Remotely Blocked</span>
        </div>
    </div>

    <!-- Client Management Table -->
    <div class=""table-card"">
        <div class=""toolbar"">
            <input type=""text"" id=""searchBox"" class=""search-box"" placeholder=""🔍 Search client, restaurant, or machine ID..."" onkeyup=""filterClients()"">
            <button class=""btn-refresh"" onclick=""loadClients()"">🔄 Refresh Clients</button>
        </div>

        <table>
            <thead>
                <tr>
                    <th>Live Status &amp; Instances</th>
                    <th>Install State</th>
                    <th>License Status</th>
                    <th>Restaurant / Client</th>
                    <th>Machine ID</th>
                    <th>Version &amp; IP</th>
                    <th>Trial Days</th>
                    <th>Last Heartbeat</th>
                    <th style=""text-align: right;"">Developer Remote Actions</th>
                </tr>
            </thead>
            <tbody id=""clientTableBody"">
                <tr><td colspan=""9"" style=""text-align: center; color: var(--text-muted);"">Loading registered POS machines...</td></tr>
            </tbody>
        </table>
    </div>

    <!-- COMPREHENSIVE CLIENT DETAILS & DIAGNOSTICS MODAL -->
    <div id=""detailsModal"" class=""details-overlay"">
        <div class=""details-modal"">
            <div class=""details-header"">
                <div class=""details-title"">
                    <h2 id=""modalClientName"">Abhishek Mahant POS Client</h2>
                    <p id=""modalClientMeta"">Machine ID: MPOS-XXXX • IP: 127.0.0.1 • v2.1.0</p>
                </div>
                <div style=""display: flex; gap: 10px; align-items: center;"">
                    <button class=""btn-refresh"" onclick=""refreshCurrentDetails()"">🔄 Refresh</button>
                    <button class=""details-close"" onclick=""closeDetailsModal()"">✕</button>
                </div>
            </div>

            <!-- Overview Stat Cards -->
            <div class=""details-stats"">
                <div class=""stat-box"">
                    <small>Live Running POS</small>
                    <div class=""val"" id=""detLiveRunning"">🟢 1 Instance Running</div>
                </div>
                <div class=""stat-box"">
                    <small>Installed Date &amp; Time</small>
                    <div class=""val"" id=""detInstalledAt"" style=""font-size: 13px;"">📅 2026-11-16 17:09</div>
                </div>
                <div class=""stat-box"">
                    <small>Uninstalled Date &amp; Time</small>
                    <div class=""val"" id=""detUninstalledAt"" style=""font-size: 13px;"">Never (Active)</div>
                </div>
                <div class=""stat-box"">
                    <small>License &amp; Key</small>
                    <div class=""val"" id=""detLicenseStatus"" style=""font-size: 13px;"">⏳ Trial (2 Days)</div>
                </div>
            </div>

            <!-- Navigation Tabs -->
            <div class=""tabs"">
                <button class=""tab-btn active"" onclick=""switchTab('tabHistory')"">⏱️ App Running History (ON / OFF)</button>
                <button class=""tab-btn"" onclick=""switchTab('tabSync')"">🔄 Data Sync History</button>
                <button class=""tab-btn"" onclick=""switchTab('tabErrors')"">⚠️ Error &amp; Diagnostics Details</button>
                <button class=""tab-btn"" onclick=""switchTab('tabResets')"">🗑️ Resets (<span id=""detResetCount"">0</span>)</button>
                <button class=""tab-btn"" onclick=""switchTab('tabTimeline')"">📜 Full Audit Timeline</button>
            </div>

            <!-- Modal Content Body -->
            <div class=""details-body"">
                <!-- Tab 1: Running On/Off History -->
                <div id=""tabHistory"" class=""tab-content active"">
                    <div style=""margin-bottom: 12px; display: flex; justify-content: space-between; align-items: center;"">
                        <span style=""font-size: 13px; color: var(--text-muted);"">History of all application launches, running uptime durations, and clean exits:</span>
                    </div>
                    <table class=""sub-table"">
                        <thead>
                            <tr>
                                <th>Status / Reason</th>
                                <th>Application &amp; PID</th>
                                <th>Started Time (ON)</th>
                                <th>Ended Time (OFF)</th>
                                <th>Duration</th>
                                <th>Executable Path</th>
                            </tr>
                        </thead>
                        <tbody id=""historyTableBody"">
                            <tr><td colspan=""6"" style=""text-align: center; color: var(--text-muted);"">No session history recorded yet.</td></tr>
                        </tbody>
                    </table>
                </div>

                <!-- Tab 2: Data Sync History -->
                <div id=""tabSync"" class=""tab-content"">
                    <div style=""margin-bottom: 12px; display: flex; justify-content: space-between; align-items: center;"">
                        <span style=""font-size: 13px; color: var(--text-muted);"">Synchronization history between local POS, Android devices, and Cloud Database:</span>
                    </div>
                    <table class=""sub-table"">
                        <thead>
                            <tr>
                                <th>Sync Time</th>
                                <th>Sync Operation</th>
                                <th>Records</th>
                                <th>Result</th>
                                <th>Details</th>
                            </tr>
                        </thead>
                        <tbody id=""syncTableBody"">
                            <tr><td colspan=""5"" style=""text-align: center; color: var(--text-muted);"">No sync activity reported yet.</td></tr>
                        </tbody>
                    </table>
                </div>

                <!-- Tab 3: Error & Diagnostics Logs -->
                <div id=""tabErrors"" class=""tab-content"">
                    <div style=""margin-bottom: 12px; display: flex; justify-content: space-between; align-items: center;"">
                        <span style=""font-size: 13px; color: var(--text-muted);"">Exceptions, warnings, network failures, or crash reports reported by client software:</span>
                    </div>
                    <table class=""sub-table"">
                        <thead>
                            <tr>
                                <th>Timestamp</th>
                                <th>Severity</th>
                                <th>Source Module</th>
                                <th>Error Message</th>
                                <th>Stack Trace Details</th>
                            </tr>
                        </thead>
                        <tbody id=""errorTableBody"">
                            <tr><td colspan=""5"" style=""text-align: center; color: var(--text-muted);"">No errors reported. POS running smoothly!</td></tr>
                        </tbody>
                    </table>
                </div>

                <!-- Tab 4: Reset History for this Client -->
                <div id=""tabResets"" class=""tab-content"">
                    <div style=""margin-bottom: 12px; display: flex; justify-content: space-between; align-items: center;"">
                        <span style=""font-size: 13px; color: var(--text-muted);"">Audit log of all reset actions (Sales, Account/GST, Register) on this terminal:</span>
                    </div>
                    <table class=""sub-table"">
                        <thead>
                            <tr>
                                <th>Time (IST)</th>
                                <th>Reset Type</th>
                                <th>Action / Title</th>
                                <th>Details</th>
                                <th>Authorized By</th>
                            </tr>
                        </thead>
                        <tbody id=""detResetTableBody"">
                            <tr><td colspan=""5"" style=""text-align: center; color: var(--text-muted);"">No reset events recorded for this machine.</td></tr>
                        </tbody>
                    </table>
                </div>

                <!-- Tab 5: Unified Timeline -->
                <div id=""tabTimeline"" class=""tab-content"">
                    <div style=""margin-bottom: 16px;"">
                        <span style=""font-size: 13px; color: var(--text-muted);"">Complete chronological lifecycle audit log from initial setup installation to current status:</span>
                    </div>
                    <ul class=""timeline-list"" id=""timelineList"">
                        <li>Loading timeline...</li>
                    </ul>
                </div>
            </div>
        </div>
    </div>

    <!-- Generic Prompt Modal -->
    <div id=""actionModal"" class=""modal-overlay"">
        <div class=""modal"">
            <h3 id=""modalTitle"">Action</h3>
            <p id=""modalPrompt"" style=""font-size: 13px; color: var(--text-muted);""></p>
            <input type=""text"" id=""modalInput"" class=""modal-input"">
            <div class=""modal-buttons"">
                <button class=""btn-cancel"" onclick=""closeModal()"">Cancel</button>
                <button class=""btn-confirm"" id=""modalConfirmBtn"" onclick=""submitModal()"">Confirm</button>
            </div>
        </div>
    </div>

    <!-- Global Reset History Modal -->
    <div id=""resetHistoryModal"" class=""modal-overlay"">
        <div class=""modal"" style=""width: 960px; max-width: 96vw; max-height: 90vh; display: flex; flex-direction: column;"">
            <div style=""display: flex; justify-content: space-between; align-items: center; margin-bottom: 10px;"">
                <h3 style=""display: flex; align-items: center; gap: 8px; font-size: 18px; color: white; margin: 0;"">
                    🗑️ Central POS Reset &amp; Audit History
                </h3>
                <button class=""details-close"" onclick=""closeResetHistoryModal()"">✕</button>
            </div>

            <p style=""font-size: 12.5px; color: var(--text-muted); line-height: 1.5; margin-bottom: 14px;"">
                Jab bhi kisi client machine par Sales Orders Reset, Account &amp; GST Ledger Reset, ya Register Reset hota hai, yahan audit record timestamp, GMV aur reason ke saath automatically save hota hai.
            </p>

            <div style=""display: flex; justify-content: space-between; align-items: center; gap: 10px; margin-bottom: 12px; flex-wrap: wrap;"">
                <div style=""display: flex; gap: 8px; align-items: center; flex-wrap: wrap;"">
                    <select id=""resetTypeFilter"" class=""modal-input"" style=""width: 220px; padding: 7px 10px; font-size: 12px;"" onchange=""filterResetHistory()"">
                        <option value="""">🔍 All Reset Types</option>
                        <option value=""OrdersReset"">🗑️ Sales &amp; Orders Reset</option>
                        <option value=""AccountGstReset"">📑 Account &amp; GST Reset</option>
                        <option value=""RegisterReset"">🔢 Register &amp; Shift Reset</option>
                    </select>
                    <input type=""text"" id=""resetSearchInput"" class=""modal-input"" placeholder=""Search client or machine ID..."" style=""width: 220px; padding: 7px 10px; font-size: 12px;"" oninput=""filterResetHistory()"">
                </div>
                <div style=""display: flex; gap: 8px;"">
                    <button type=""button"" style=""background: #0284C7; color: white; padding: 7px 14px; border-radius: 6px; font-weight: 600; font-size: 12px; border: none; cursor: pointer; display: flex; align-items: center; gap: 6px;"" onclick=""loadResetHistory()"">
                        🔄 Refresh
                    </button>
                    <button type=""button"" style=""background: #DC2626; color: white; padding: 7px 14px; border-radius: 6px; font-weight: 600; font-size: 12px; border: none; cursor: pointer; display: flex; align-items: center; gap: 6px;"" onclick=""clearResetHistory()"">
                        🧹 Clear History
                    </button>
                </div>
            </div>

            <div style=""flex: 1; overflow-y: auto; border: 1px solid var(--border-color); border-radius: 8px; background: rgba(15, 23, 42, 0.6); max-height: 52vh;"">
                <table style=""width: 100%; border-collapse: collapse; font-size: 12px; text-align: left;"">
                    <thead style=""background: #1E293B; position: sticky; top: 0; z-index: 2;"">
                        <tr style=""border-bottom: 1px solid var(--border-color);"">
                            <th style=""padding: 10px 12px; color: #94A3B8; width: 140px;"">Time (IST)</th>
                            <th style=""padding: 10px 12px; color: #94A3B8; width: 180px;"">Client / Machine</th>
                            <th style=""padding: 10px 12px; color: #94A3B8; width: 150px;"">Reset Type</th>
                            <th style=""padding: 10px 12px; color: #94A3B8; width: 180px;"">Action</th>
                            <th style=""padding: 10px 12px; color: #94A3B8;"">Audit Details</th>
                            <th style=""padding: 10px 12px; color: #94A3B8; width: 110px;"">User</th>
                        </tr>
                    </thead>
                    <tbody id=""resetHistoryTableBody"">
                        <tr>
                            <td colspan=""6"" style=""padding: 24px; text-align: center; color: var(--text-muted);"">Loading reset records...</td>
                        </tr>
                    </tbody>
                </table>
            </div>

            <div style=""display: flex; justify-content: space-between; align-items: center; margin-top: 14px; font-size: 12px; color: var(--text-muted);"">
                <span id=""resetHistoryCountText"">Total 0 reset events logged</span>
                <button class=""btn-cancel"" onclick=""closeResetHistoryModal()"">Close</button>
            </div>
        </div>
    </div>

    <!-- Master Password Recovery Modal -->
    <div id=""masterRecoveryModal"" class=""modal-overlay"">
        <div class=""modal"" style=""width: 920px; max-width: 96vw; max-height: 90vh; display: flex; flex-direction: column;"">
            <div style=""display: flex; justify-content: space-between; align-items: center; margin-bottom: 10px;"">
                <h3 style=""font-size: 18px; color: #FBBF24; margin: 0;"">🔐 Master PIN &amp; Password Recovery (Developer Only)</h3>
                <button class=""details-close"" onclick=""closeMasterRecoveryModal()"">✕</button>
            </div>
            <p style=""font-size: 12.5px; color: var(--text-muted); margin-bottom: 12px; line-height: 1.5;"">
                Enter your <strong>Developer Password</strong> (configured via <code>DEVELOPER_MASTER_PASSWORD</code> on Render) to view encrypted Master PIN/Password escrow records or generate today's offline reset code. Every access is audit-logged.
            </p>
            <div style=""display: flex; gap: 8px; flex-wrap: wrap; align-items: center; margin-bottom: 12px;"">
                <input type=""password"" id=""devRecoveryPwd"" class=""modal-input"" placeholder=""Developer Password"" style=""width: 240px; margin: 0; padding: 9px 10px;"">
                <input type=""text"" id=""devRecoveryMachineId"" class=""modal-input"" placeholder=""Machine ID (optional filter, e.g. MPOS-...)"" style=""width: 260px; margin: 0; padding: 9px 10px;"">
                <button type=""button"" onclick=""fetchMasterRecovery()"" style=""background: #D97706; color: white; padding: 9px 14px; border-radius: 8px; border: none; font-weight: 700; cursor: pointer;"">👁️ Show Master Password</button>
                <button type=""button"" onclick=""generateOfflineResetCode()"" style=""background: #0284C7; color: white; padding: 9px 14px; border-radius: 8px; border: none; font-weight: 700; cursor: pointer;"">🔑 Offline Reset Code</button>
                <button type=""button"" onclick=""loadMasterRecoveryAudit()"" style=""background: #334155; color: white; padding: 9px 12px; border-radius: 8px; border: none; font-weight: 600; cursor: pointer;"">📋 Audit</button>
            </div>
            <div id=""masterRecoveryStatus"" style=""font-size: 12.5px; margin-bottom: 10px; color: #38BDF8;""></div>
            <div id=""offlineCodeBox"" style=""display:none; background:#0F172A; border:1px solid #0284C7; border-radius:8px; padding:12px; margin-bottom:12px; font-size:13px;""></div>
            <div style=""flex:1; overflow-y:auto; border:1px solid var(--border-color); border-radius:8px; background:rgba(15,23,42,0.6); max-height:46vh;"">
                <table style=""width:100%; border-collapse:collapse; font-size:12px; text-align:left;"">
                    <thead id=""masterRecoveryThead"" style=""background:#1E293B; position:sticky; top:0;"">
                        <tr>
                            <th style=""padding:10px;"">Machine ID</th>
                            <th style=""padding:10px;"">Restaurant / User</th>
                            <th style=""padding:10px;"">Username</th>
                            <th style=""padding:10px;"">Master PIN</th>
                            <th style=""padding:10px;"">Master Password</th>
                            <th style=""padding:10px;"">Updated</th>
                        </tr>
                    </thead>
                    <tbody id=""masterRecoveryTbody"">
                        <tr><td colspan=""6"" style=""padding:20px; text-align:center; color:var(--text-muted);"">Enter developer password to unlock records.</td></tr>
                    </tbody>
                </table>
            </div>
            <div style=""display:flex; justify-content:flex-end; margin-top:12px;"">
                <button class=""btn-cancel"" onclick=""closeMasterRecoveryModal()"">Close</button>
            </div>
        </div>
    </div>

    <script>
        let allClients = [];
        let activeModalAction = null;
        let activeModalMachineId = null;
        let currentDetailsMachineId = null;
        let allResetHistory = [];

        async function updateResetBadge() {
            try {
                const res = await fetch('/api/license/resets?limit=1');
                const data = await res.json();
                const badge = document.getElementById('resetHistoryBadge');
                if (badge && data && data.total !== undefined) {
                    badge.innerText = data.total;
                }
            } catch { }
        }

        async function openResetHistoryModal() {
            document.getElementById('resetHistoryModal').style.display = 'flex';
            await loadResetHistory();
        }

        function closeResetHistoryModal() {
            document.getElementById('resetHistoryModal').style.display = 'none';
        }

        function getResetTypeBadge(type) {
            switch (type) {
                case 'OrdersReset':
                    return '<span style=""background: rgba(220,38,38,0.25); color: #FCA5A5; padding: 3px 8px; border-radius: 6px; font-weight: 700; font-size: 11px;"">🗑️ Orders / Sales Reset</span>';
                case 'AccountGstReset':
                    return '<span style=""background: rgba(245,158,11,0.25); color: #FCD34D; padding: 3px 8px; border-radius: 6px; font-weight: 700; font-size: 11px;"">📑 Account &amp; GST Reset</span>';
                case 'RegisterReset':
                    return '<span style=""background: rgba(168,85,247,0.25); color: #D8B4FE; padding: 3px 8px; border-radius: 6px; font-weight: 700; font-size: 11px;"">🔢 Register / Shift Reset</span>';
                default:
                    return `<span style=""background: rgba(148,163,184,0.2); color: #CBD5E1; padding: 3px 8px; border-radius: 6px; font-weight: 700; font-size: 11px;"">⚠️ ${escapeHtml(type || 'Reset')}</span>`;
            }
        }

        async function loadResetHistory() {
            const tableBody = document.getElementById('resetHistoryTableBody');
            tableBody.innerHTML = '<tr><td colspan=""6"" style=""padding: 24px; text-align: center; color: var(--text-muted);"">⏳ Loading reset records...</td></tr>';
            try {
                const res = await fetch('/api/license/resets?limit=200');
                const data = await res.json();
                allResetHistory = data.items || [];
                document.getElementById('resetHistoryCountText').innerText = `Total ${data.total || allResetHistory.length} reset events logged`;
                const badge = document.getElementById('resetHistoryBadge');
                if (badge) badge.innerText = data.total || allResetHistory.length;
                filterResetHistory();
            } catch (err) {
                tableBody.innerHTML = `<tr><td colspan=""6"" style=""padding: 24px; text-align: center; color: #EF4444;"">❌ Failed to load reset history: ${err.message}</td></tr>`;
            }
        }

        function filterResetHistory() {
            const typeFilter = document.getElementById('resetTypeFilter').value;
            const search = document.getElementById('resetSearchInput').value.toLowerCase().trim();
            const tableBody = document.getElementById('resetHistoryTableBody');

            let filtered = allResetHistory;
            if (typeFilter) {
                filtered = filtered.filter(item => item.resetType === typeFilter);
            }
            if (search) {
                filtered = filtered.filter(item =>
                    (item.clientName && item.clientName.toLowerCase().includes(search)) ||
                    (item.machineId && item.machineId.toLowerCase().includes(search)) ||
                    (item.title && item.title.toLowerCase().includes(search)) ||
                    (item.details && item.details.toLowerCase().includes(search)) ||
                    (item.authorizedBy && item.authorizedBy.toLowerCase().includes(search))
                );
            }

            if (filtered.length === 0) {
                tableBody.innerHTML = '<tr><td colspan=""6"" style=""padding: 24px; text-align: center; color: var(--text-muted);"">No matching reset events found.</td></tr>';
                return;
            }

            tableBody.innerHTML = filtered.map(r => `
                <tr style=""border-bottom: 1px solid rgba(51, 65, 85, 0.4);"">
                    <td style=""padding: 10px 12px; white-space: nowrap;"">
                        <div style=""font-weight: 600; color: #E2E8F0;"">${formatDate(r.timestamp)}</div>
                        <div style=""font-size: 10.5px; color: var(--text-muted);"">${timeAgo(new Date(r.timestamp))}</div>
                    </td>
                    <td style=""padding: 10px 12px;"">
                        <div style=""font-weight: 700; color: white;"">${escapeHtml(r.clientName || 'Unknown')}</div>
                        <div style=""font-family: monospace; font-size: 10.5px; color: var(--accent-cyan);"">${escapeHtml(r.machineId)}</div>
                    </td>
                    <td style=""padding: 10px 12px;"">${getResetTypeBadge(r.resetType)}</td>
                    <td style=""padding: 10px 12px; font-weight: 600; color: #F1F5F9;"">${escapeHtml(r.title)}</td>
                    <td style=""padding: 10px 12px; color: #CBD5E1; line-height: 1.4;"">${escapeHtml(r.details || '—')}</td>
                    <td style=""padding: 10px 12px; color: #94A3B8; font-weight: 600;"">${escapeHtml(r.authorizedBy || 'System')}</td>
                </tr>
            `).join('');
        }

        async function clearResetHistory() {
            if (!confirm('Kya aap saara Reset History log delete karna chahte hain?')) return;
            try {
                const res = await fetch('/api/license/resets/clear', { method: 'POST' });
                const data = await res.json();
                if (data.success) {
                    await loadResetHistory();
                    await updateResetBadge();
                }
            } catch (err) {
                alert('Error clearing history: ' + err.message);
            }
        }

        async function loadClients() {
            try {
                const res = await fetch('/api/license/clients');
                allClients = await res.json();
                renderMetrics(allClients);
                renderTable(allClients);

                // If details modal is open for a client, refresh its live data in background
                if (currentDetailsMachineId) {
                    refreshCurrentDetails();
                }
            } catch (err) {
                console.error('Failed to load clients:', err);
            }
        }

        function renderMetrics(clients) {
            let totalRunningSoftware = 0;
            let installedCount = 0;
            let uninstalledCount = 0;
            let activeCount = 0;
            let trialCount = 0;
            let suspendedCount = 0;

            clients.forEach(c => {
                totalRunningSoftware += (c.runningCount || 0);
                if (c.installState === 'Uninstalled') {
                    uninstalledCount++;
                } else {
                    installedCount++;
                }
                if (c.status === 'Active') activeCount++;
                if (c.status === 'Trial') trialCount++;
                if (c.status === 'Suspended' || c.status === 'Expired') suspendedCount++;
            });

            document.getElementById('kpiRunning').innerText = totalRunningSoftware;
            document.getElementById('kpiInstalled').innerText = installedCount;
            document.getElementById('kpiUninstalled').innerText = uninstalledCount;
            document.getElementById('kpiActive').innerText = activeCount;
            document.getElementById('kpiTrial').innerText = trialCount;
            document.getElementById('kpiSuspended').innerText = suspendedCount;
        }

        function renderTable(clients) {
            const tbody = document.getElementById('clientTableBody');
            if (clients.length === 0) {
                tbody.innerHTML = '<tr><td colspan=""9"" style=""text-align: center; padding: 30px; color: var(--text-muted);"">No POS clients registered yet. Start your POS to register automatically.</td></tr>';
                return;
            }

            const now = new Date();
            tbody.innerHTML = clients.map(c => {
                const lastSeen = new Date(c.lastHeartbeatAt);
                const runningCount = c.runningCount || 0;
                const isRunning = runningCount > 0;
                const statusBadge = getStatusBadge(c.status);

                let liveBadge = '';
                if (isRunning) {
                    liveBadge = `<span class=""badge badge-running"" onclick=""openDetailsModal('${c.machineId}')"" title=""Click to view live instances &amp; history""><span class=""pulse-dot dot-online""></span> 🟢 ${runningCount} POS RUNNING</span>`;
                } else {
                    liveBadge = `<span class=""badge badge-offline"" onclick=""openDetailsModal('${c.machineId}')"" title=""Click to view history""><span class=""pulse-dot dot-offline""></span> ⚪ OFFLINE (0 Running)</span>`;
                }

                // Render active sessions
                let instancesHtml = '';
                if (c.activeInstances && c.activeInstances.length > 0) {
                    instancesHtml = `<div style=""margin-top: 4px;"">` + c.activeInstances.map(i => {
                        const app = i.appName || 'POS';
                        const pid = i.processId ? `PID:${i.processId}` : '';
                        return `<span class=""instance-pill"" onclick=""openDetailsModal('${c.machineId}')"" title=""Started: ${formatDate(i.startedAt)}"">💻 ${escapeHtml(app)} ${pid ? '(' + pid + ')' : ''}</span>`;
                    }).join(' ') + `</div>`;
                }

                let installBadge = '';
                if (c.installState === 'Uninstalled') {
                    const uninstalledTime = c.uninstalledAt ? timeAgo(new Date(c.uninstalledAt)) : 'Recently';
                    installBadge = `<span class=""badge badge-uninstalled"" onclick=""openDetailsModal('${c.machineId}')"" title=""Uninstalled: ${c.uninstalledAt || ''}"">❌ Uninstalled (${uninstalledTime})</span>`;
                } else {
                    const installedTime = c.installedAt ? timeAgo(new Date(c.installedAt)) : 'Active';
                    installBadge = `<span class=""badge badge-installed"" onclick=""openDetailsModal('${c.machineId}')"" title=""Installed: ${c.installedAt || ''}"">📦 Installed</span>`;
                }

                return `
                    <tr>
                        <td>
                            ${liveBadge}
                            ${instancesHtml}
                        </td>
                        <td>${installBadge}</td>
                        <td>${statusBadge}</td>
                        <td class=""client-info"" onclick=""openDetailsModal('${c.machineId}')"">
                            <strong>${escapeHtml(c.restaurantName || 'Unnamed')} ↗</strong>
                            <span>👤 ${escapeHtml(c.clientName || 'Owner')} • 📞 ${escapeHtml(c.phoneNumber || 'N/A')}</span>
                        </td>
                        <td>
                            <span class=""machine-id"" title=""Click to copy"" onclick=""copyText('${c.machineId}')"">${c.machineId}</span>
                        </td>
                        <td>
                            <div style=""font-size: 12px;"">v${escapeHtml(c.clientVersion)}</div>
                            <div style=""font-size: 11px; color: var(--text-muted);"">${escapeHtml(c.clientIp)}</div>
                        </td>
                        <td>
                            <strong style=""color: ${c.status === 'Active' ? '#34D399' : c.trialDaysRemaining > 3 ? '#FBBF24' : '#F87171'}"">
                                ${c.status === 'Active' ? '∞ Permanent' : c.trialDaysRemaining + ' Days'}
                            </strong>
                        </td>
                        <td>
                            <span class=""pulse-dot ${isRunning ? 'dot-online' : 'dot-offline'}"" title=""${isRunning ? 'Running' : 'Offline'}""></span>
                            <span style=""font-size: 12px; margin-left: 6px;"">${timeAgo(lastSeen)}</span>
                        </td>
                        <td style=""text-align: right;"">
                            <div class=""action-group"" style=""justify-content: flex-end;"">
                                <button class=""btn-action btn-act-details"" onclick=""openDetailsModal('${c.machineId}')"" title=""View Live Diagnostics, Running History, Sync &amp; Errors"">📊 History &amp; Logs</button>
                                <button class=""btn-action btn-act-activate"" onclick=""remoteAction('${c.machineId}', 'Activate')"" title=""Make Permanent Licensed"">🟢 Activate</button>
                                <button class=""btn-action btn-act-trial"" onclick=""promptSetTrial('${c.machineId}')"" title=""Set Trial Expiry"">⏳ Set Trial</button>
                                <button class=""btn-action btn-act-kill"" onclick=""remoteAction('${c.machineId}', 'Suspend')"" title=""Instant Remote Kill Switch"">🛑 Suspend</button>
                                <button class=""btn-action btn-act-key"" onclick=""showKey('${c.machineId}')"" title=""Get Offline Key"">🔑 Key</button>
                                <button class=""btn-action"" style=""background: #334155; color: #EF4444; border: 1px solid #475569;"" onclick=""deleteClient('${c.machineId}')"" title=""Delete Record"">🗑️</button>
                            </div>
                        </td>
                    </tr>
                `;
            }).join('');
        }

        // OPEN COMPREHENSIVE DETAILS MODAL
        async function openDetailsModal(machineId) {
            currentDetailsMachineId = machineId;
            document.getElementById('detailsModal').style.display = 'flex';
            await refreshCurrentDetails();
        }

        async function refreshCurrentDetails() {
            if (!currentDetailsMachineId) return;
            try {
                const res = await fetch(`/api/license/clients/${currentDetailsMachineId}/details`);
                if (!res.ok) return;
                const d = await res.json();
                renderDetailsView(d);
            } catch (err) {
                console.error('Failed to load client details:', err);
            }
        }

        function closeDetailsModal() {
            currentDetailsMachineId = null;
            document.getElementById('detailsModal').style.display = 'none';
        }

        function renderDetailsView(d) {
            const lic = d.license;
            document.getElementById('modalClientName').innerText = lic.restaurantName || 'Restaurant POS Machine';
            document.getElementById('modalClientMeta').innerText = `Machine ID: ${lic.machineId} • Owner: ${lic.clientName} (${lic.phoneNumber || 'No phone'}) • IP: ${lic.clientIp} • v${lic.clientVersion}`;

            // Top Summary Boxes
            const runningCount = lic.runningCount || 0;
            const liveBox = document.getElementById('detLiveRunning');
            if (runningCount > 0) {
                liveBox.innerHTML = `<span style=""color: #34D399;"">🟢 ${runningCount} App Instance(s) Running</span>`;
            } else {
                liveBox.innerHTML = `<span style=""color: #94A3B8;"">⚪ OFFLINE (0 Running)</span>`;
            }

            document.getElementById('detInstalledAt').innerText = lic.installedAt ? formatDate(lic.installedAt) : '📅 ' + formatDate(lic.registeredAt);
            
            const uninstBox = document.getElementById('detUninstalledAt');
            if (lic.installState === 'Uninstalled') {
                uninstBox.innerHTML = `<span style=""color: #F87171;"">❌ Uninstalled on ${formatDate(lic.uninstalledAt)}</span>`;
            } else {
                uninstBox.innerHTML = `<span style=""color: #38BDF8;"">📦 Active Installed</span>`;
            }

            const licBox = document.getElementById('detLicenseStatus');
            if (lic.status === 'Active') {
                licBox.innerHTML = `<span style=""color: #34D399;"">🟢 Permanent Licensed</span>`;
            } else if (lic.status === 'Suspended') {
                licBox.innerHTML = `<span style=""color: #F87171;"">🛑 Suspended / Killed</span>`;
            } else {
                licBox.innerHTML = `<span style=""color: #FBBF24;"">⏳ Trial (${lic.trialDaysRemaining} Days left)</span>`;
            }

            // 1. Session History Table
            const histBody = document.getElementById('historyTableBody');
            if (!d.sessionHistory || d.sessionHistory.length === 0) {
                histBody.innerHTML = '<tr><td colspan=""6"" style=""text-align: center; color: var(--text-muted); padding: 20px;"">No application session logs recorded yet.</td></tr>';
            } else {
                histBody.innerHTML = d.sessionHistory.map(s => {
                    const isNow = s.isActive;
                    const statusBadge = isNow
                        ? '<span class=""badge badge-running""><span class=""pulse-dot dot-online""></span> RUNNING NOW</span>'
                        : `<span style=""color: #94A3B8; font-size: 11px;"">● ${escapeHtml(s.exitReason || 'Closed')}</span>`;

                    const durationStr = isNow
                        ? `<span style=""color: #34D399; font-weight: 700;"">Live Running...</span>`
                        : formatDuration(s.durationSeconds);

                    return `
                        <tr>
                            <td>${statusBadge}</td>
                            <td><strong>${escapeHtml(s.appName)}</strong> <span style=""color: var(--accent-cyan);"">(PID: ${s.processId})</span></td>
                            <td>${formatDate(s.startedAt)}</td>
                            <td>${s.endedAt ? formatDate(s.endedAt) : '<em style=""color: #34D399;"">Still Active</em>'}</td>
                            <td>${durationStr}</td>
                            <td style=""font-family: monospace; font-size: 11px; color: var(--text-muted);"" title=""${escapeHtml(s.appPath)}"">${escapeHtml(s.appPath || 'N/A')}</td>
                        </tr>
                    `;
                }).join('');
            }

            // 2. Data Sync Table
            const syncBody = document.getElementById('syncTableBody');
            if (!d.syncLogs || d.syncLogs.length === 0) {
                syncBody.innerHTML = '<tr><td colspan=""5"" style=""text-align: center; color: var(--text-muted); padding: 20px;"">No data sync events reported yet.</td></tr>';
            } else {
                syncBody.innerHTML = d.syncLogs.map(s => {
                    const isOk = s.status === 'Success';
                    const resBadge = isOk
                        ? '<span style=""color: #34D399; font-weight: 700;"">🟢 Success</span>'
                        : '<span style=""color: #EF4444; font-weight: 700;"">🔴 Failed</span>';

                    return `
                        <tr>
                            <td>${formatDate(s.timestamp)}</td>
                            <td><strong>${escapeHtml(s.syncType)}</strong></td>
                            <td><span style=""background: #1E293B; padding: 2px 8px; border-radius: 4px; color: white;"">${s.recordsCount} Items</span></td>
                            <td>${resBadge}</td>
                            <td style=""color: var(--text-muted);"">${escapeHtml(s.details || 'Sync completed.')}</td>
                        </tr>
                    `;
                }).join('');
            }

            // 3. Error Logs Table
            const errBody = document.getElementById('errorTableBody');
            if (!d.errorLogs || d.errorLogs.length === 0) {
                errBody.innerHTML = '<tr><td colspan=""5"" style=""text-align: center; color: #34D399; padding: 20px;"">🟢 Clean Health! No application errors reported for this POS.</td></tr>';
            } else {
                errBody.innerHTML = d.errorLogs.map(e => {
                    const isCrit = e.severity === 'Critical' || e.severity === 'Error';
                    const sevColor = isCrit ? '#EF4444' : '#F59E0B';
                    return `
                        <tr>
                            <td>${formatDate(e.timestamp)}</td>
                            <td><span style=""color: ${sevColor}; font-weight: 700;"">● ${escapeHtml(e.severity)}</span></td>
                            <td><strong>${escapeHtml(e.source)}</strong></td>
                            <td style=""color: #F87171; max-width: 320px;"">${escapeHtml(e.message)}</td>
                            <td style=""font-family: monospace; font-size: 11px; color: var(--text-muted); max-width: 250px; overflow: hidden; text-overflow: ellipsis; white-space: nowrap;"" title=""${escapeHtml(e.stackTrace)}"">${escapeHtml(e.stackTrace || 'No stack trace')}</td>
                        </tr>
                    `;
                }).join('');
            }

            // 4. Combined Timeline
            const timeList = document.getElementById('timelineList');
            if (!d.timeline || d.timeline.length === 0) {
                timeList.innerHTML = '<li style=""color: var(--text-muted); padding: 10px;"">No audit timeline entries found.</li>';
            } else {
                timeList.innerHTML = d.timeline.map(t => {
                    let dotColor = '#38BDF8';
                    let icon = '📌';
                    if (t.eventType === 'Installed') { dotColor = '#38BDF8'; icon = '📦'; }
                    else if (t.eventType === 'Uninstalled') { dotColor = '#EF4444'; icon = '❌'; }
                    else if (t.eventType === 'AppStarted') { dotColor = '#10B981'; icon = '🟢'; }
                    else if (t.eventType === 'AppExited') { dotColor = '#94A3B8'; icon = '⚪'; }
                    else if (t.eventType === 'Sync') { dotColor = '#06B6D4'; icon = '🔄'; }
                    else if (t.eventType === 'Error') { dotColor = '#EF4444'; icon = '⚠️'; }
                    else if (t.eventType === 'Activate') { dotColor = '#10B981'; icon = '🔑'; }
                    else if (t.eventType === 'Suspend') { dotColor = '#DC2626'; icon = '🛑'; }

                    return `
                        <li class=""timeline-item"">
                            <div class=""timeline-dot"" style=""border-color: ${dotColor};"">${icon}</div>
                            <div class=""timeline-time"">${formatDate(t.timestamp)} (${timeAgo(new Date(t.timestamp))})</div>
                            <div class=""timeline-title"">${escapeHtml(t.title)}</div>
                            <div class=""timeline-desc"">${escapeHtml(t.details)}</div>
                        </li>
                    `;
                }).join('');
            }

            // 5. Reset History for this specific Machine
            try {
                fetch(`/api/license/resets?machineId=${encodeURIComponent(d.license.machineId)}&limit=50`)
                    .then(res => res.json())
                    .then(rData => {
                        const rItems = rData.items || [];
                        const rCountBadge = document.getElementById('detResetCount');
                        if (rCountBadge) rCountBadge.innerText = rItems.length;

                        const rBody = document.getElementById('detResetTableBody');
                        if (rItems.length === 0) {
                            rBody.innerHTML = '<tr><td colspan=""5"" style=""text-align: center; color: var(--text-muted); padding: 20px;"">No reset actions performed on this machine yet.</td></tr>';
                        } else {
                            rBody.innerHTML = rItems.map(r => `
                                <tr>
                                    <td>${formatDate(r.timestamp)} (${timeAgo(new Date(r.timestamp))})</td>
                                    <td>${getResetTypeBadge(r.resetType)}</td>
                                    <td style=""font-weight: 600; color: white;"">${escapeHtml(r.title)}</td>
                                    <td style=""color: #CBD5E1;"">${escapeHtml(r.details || '—')}</td>
                                    <td style=""color: #94A3B8;"">${escapeHtml(r.authorizedBy || 'System')}</td>
                                </tr>
                            `).join('');
                        }
                    })
                    .catch(() => {});
            } catch {}
        }

        function switchTab(tabId) {
            document.querySelectorAll('.tab-btn').forEach(b => b.classList.remove('active'));
            document.querySelectorAll('.tab-content').forEach(c => c.classList.remove('active'));
            
            event.target.classList.add('active');
            document.getElementById(tabId).classList.add('active');
        }

        function formatDuration(sec) {
            if (!sec || sec <= 0) return '< 1 min';
            const m = Math.floor(sec / 60);
            const s = sec % 60;
            const h = Math.floor(m / 60);
            if (h > 0) return `${h}h ${m % 60}m`;
            return `${m}m ${s}s`;
        }

        function formatDate(dStr) {
            if (!dStr) return '';
            const d = new Date(dStr);
            if (isNaN(d.getTime())) return dStr;
            return d.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' }) + ' ' + 
                   d.toLocaleTimeString('en-IN', { hour: '2-digit', minute: '2-digit', second: '2-digit' });
        }

        function getStatusBadge(status) {
            switch (status) {
                case 'Active': return '<span class=""badge badge-active"">● Active</span>';
                case 'Trial': return '<span class=""badge badge-trial"">⏳ Trial</span>';
                case 'Suspended': return '<span class=""badge badge-suspended"">🛑 Killed / Suspended</span>';
                case 'Expired': return '<span class=""badge badge-expired"">⚠️ Expired</span>';
                default: return `<span class=""badge"">${status}</span>`;
            }
        }

        function filterClients() {
            const q = document.getElementById('searchBox').value.toLowerCase();
            const filtered = allClients.filter(c => 
                (c.restaurantName && c.restaurantName.toLowerCase().includes(q)) ||
                (c.clientName && c.clientName.toLowerCase().includes(q)) ||
                (c.machineId && c.machineId.toLowerCase().includes(q)) ||
                (c.phoneNumber && c.phoneNumber.toLowerCase().includes(q))
            );
            renderTable(filtered);
        }

        async function remoteAction(machineId, action, extra = {}) {
            if (action === 'Suspend') {
                if (!confirm(`Are you sure you want to REMOTELY SUSPEND machine ${machineId}? The POS will be immediately locked on next check!`)) return;
            }
            try {
                const res = await fetch('/api/license/control', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ machineId, action, ...extra })
                });
                const result = await res.json();
                if (result.success) {
                    await loadClients();
                } else {
                    alert('Error: ' + result.message);
                }
            } catch (err) {
                alert('Action failed: ' + err.message);
            }
        }

        async function deleteClient(machineId) {
            if (!confirm(`Delete client record ${machineId}? (If POS reconnects, it will re-register).`)) return;
            try {
                const res = await fetch(`/api/license/clients/${machineId}`, { method: 'DELETE' });
                const result = await res.json();
                if (result.success) {
                    await loadClients();
                }
            } catch (err) {
                alert('Delete failed: ' + err.message);
            }
        }

        function promptSetTrial(machineId) {
            activeModalMachineId = machineId;
            activeModalAction = 'SetTrial';
            document.getElementById('modalTitle').innerText = 'Set Trial Days';
            document.getElementById('modalPrompt').innerText = 'Enter number of days for trial period:';
            document.getElementById('modalInput').value = '15';
            document.getElementById('actionModal').style.display = 'flex';
        }

        function promptMessage(machineId, currentMsg) {
            activeModalMachineId = machineId;
            activeModalAction = 'SetMessage';
            document.getElementById('modalTitle').innerText = 'Send Developer Message';
            document.getElementById('modalPrompt').innerText = 'Enter broadcast message displayed inside client POS:';
            document.getElementById('modalInput').value = currentMsg || '';
            document.getElementById('actionModal').style.display = 'flex';
        }

        async function showKey(machineId) {
            try {
                const res = await fetch(`/api/license/generate-key/${machineId}`);
                const data = await res.json();
                alert(`Permanent Offline Activation Key for ${machineId}:\n\n${data.activationKey}\n\nClient can enter this in POS Lock Screen to activate offline permanently!`);
            } catch (err) {
                alert('Failed to generate key: ' + err.message);
            }
        }

        function closeModal() {
            document.getElementById('actionModal').style.display = 'none';
        }

        async function submitModal() {
            const val = document.getElementById('modalInput').value.trim();
            if (activeModalAction === 'SetTrial') {
                const days = parseInt(val) || 15;
                await remoteAction(activeModalMachineId, 'SetTrial', { trialDays: days });
            } else if (activeModalAction === 'SetMessage') {
                await remoteAction(activeModalMachineId, 'SetMessage', { developerMessage: val });
            }
            closeModal();
        }

        function copyText(txt) {
            navigator.clipboard.writeText(txt);
            alert('Copied to clipboard: ' + txt);
        }

        function timeAgo(date) {
            const seconds = Math.floor((new Date() - date) / 1000);
            if (seconds < 30) return 'Just now';
            if (seconds < 60) return seconds + 's ago';
            const minutes = Math.floor(seconds / 60);
            if (minutes < 60) return minutes + 'm ago';
            const hours = Math.floor(minutes / 60);
            if (hours < 24) return hours + 'h ago';
            return Math.floor(hours / 24) + 'd ago';
        }

        function escapeHtml(text) {
            if (!text) return '';
            return text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/""/g, '&quot;');
        }

        // Master Recovery Modal (Developer Only)
        function openMasterRecoveryModal() {
            document.getElementById('masterRecoveryModal').style.display = 'flex';
            document.getElementById('offlineCodeBox').style.display = 'none';
            document.getElementById('masterRecoveryStatus').innerText = '';
        }

        function closeMasterRecoveryModal() {
            document.getElementById('masterRecoveryModal').style.display = 'none';
            document.getElementById('devRecoveryPwd').value = '';
            document.getElementById('masterRecoveryTbody').innerHTML = '<tr><td colspan=""6"" style=""padding:20px; text-align:center; color:var(--text-muted);"">Locked. Enter developer password to view records.</td></tr>';
            document.getElementById('offlineCodeBox').style.display = 'none';
        }

        async function fetchMasterRecovery() {
            const pwd = document.getElementById('devRecoveryPwd').value;
            const mid = document.getElementById('devRecoveryMachineId').value.trim();
            const statusEl = document.getElementById('masterRecoveryStatus');
            if (!pwd) { statusEl.style.color = '#F87171'; statusEl.innerText = 'Please enter Developer Password.'; return; }
            statusEl.style.color = '#38BDF8'; statusEl.innerText = 'Verifying and decrypting...';
            try {
                const res = await fetch('/api/master-recovery/view', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ developerPassword: pwd, machineId: mid || null })
                });
                const data = await res.json();
                if (!res.ok || !data.success) {
                    statusEl.style.color = '#F87171';
                    statusEl.innerText = data.error || 'Access denied.';
                    return;
                }
                document.getElementById('masterRecoveryThead').innerHTML = '<tr><th style=""padding:10px;"">Machine ID</th><th style=""padding:10px;"">Restaurant / Name</th><th style=""padding:10px;"">Username</th><th style=""padding:10px;"">Master PIN</th><th style=""padding:10px;"">Master Password</th><th style=""padding:10px;"">Updated</th></tr>';
                const tbody = document.getElementById('masterRecoveryTbody');
                if (!data.items || data.items.length === 0) {
                    tbody.innerHTML = '<tr><td colspan=""6"" style=""padding:20px; text-align:center; color:var(--text-muted);"">No Master escrow records found yet.</td></tr>';
                } else {
                    tbody.innerHTML = data.items.map(it => `<tr style=""border-bottom:1px solid var(--border-color);"">
                        <td style=""padding:10px; font-family:monospace; color:#38BDF8;"">${escapeHtml(it.machineId)}</td>
                        <td style=""padding:10px;"">${escapeHtml(it.restaurantName || '-')}<br><small style=""color:#94A3B8;"">${escapeHtml(it.fullName)}</small></td>
                        <td style=""padding:10px;"">@${escapeHtml(it.username)}</td>
                        <td style=""padding:10px; font-weight:700; color:#FBBF24; font-family:monospace;"">${escapeHtml(it.pinCode)} <button onclick=""copyText('${escapeHtml(it.pinCode)}')"" style=""font-size:10px; margin-left:4px; background:#334155; color:white; border:none; border-radius:4px; padding:2px 6px; cursor:pointer;"">Copy</button></td>
                        <td style=""padding:10px; font-weight:700; color:#34D399; font-family:monospace;"">${escapeHtml(it.password || '-')}</td>
                        <td style=""padding:10px; color:#94A3B8;"">${formatDate(it.updatedAtUtc)}</td>
                    </tr>`).join('');
                }
                statusEl.style.color = '#34D399';
                statusEl.innerText = `Unlocked ${data.count} Master record(s). Audit logged.`;
            } catch (err) {
                statusEl.style.color = '#F87171';
                statusEl.innerText = 'Error: ' + err.message;
            }
        }

        async function generateOfflineResetCode() {
            const pwd = document.getElementById('devRecoveryPwd').value;
            const mid = document.getElementById('devRecoveryMachineId').value.trim();
            const statusEl = document.getElementById('masterRecoveryStatus');
            const box = document.getElementById('offlineCodeBox');
            if (!pwd || !mid) { statusEl.style.color = '#F87171'; statusEl.innerText = 'Enter both Developer Password and Machine ID.'; return; }
            try {
                const res = await fetch('/api/master-recovery/offline-code', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ developerPassword: pwd, machineId: mid })
                });
                const data = await res.json();
                if (!res.ok || !data.success) {
                    statusEl.style.color = '#F87171';
                    statusEl.innerText = data.error || 'Failed to generate code.';
                    box.style.display = 'none';
                    return;
                }
                box.style.display = 'block';
                box.innerHTML = `<strong>Today's Offline Reset Code (${escapeHtml(data.dateUtc)} UTC)</strong> for <span style=""color:#38BDF8;font-family:monospace;"">${escapeHtml(data.machineId)}</span>:<br><span style=""font-size:20px;font-weight:800;color:#FBBF24;font-family:monospace;letter-spacing:2px;"">${escapeHtml(data.recoveryCode)}</span> <button onclick=""copyText('${escapeHtml(data.recoveryCode)}')"" style=""margin-left:8px;background:#0284C7;color:white;border:none;border-radius:6px;padding:4px 10px;cursor:pointer;font-weight:600;"">Copy</button>`;
                statusEl.style.color = '#34D399';
                statusEl.innerText = 'Offline reset code generated and audit logged.';
            } catch (err) {
                statusEl.style.color = '#F87171';
                statusEl.innerText = 'Error: ' + err.message;
            }
        }

        async function loadMasterRecoveryAudit() {
            const pwd = document.getElementById('devRecoveryPwd').value;
            const statusEl = document.getElementById('masterRecoveryStatus');
            if (!pwd) { statusEl.style.color = '#F87171'; statusEl.innerText = 'Enter Developer Password to load audit logs.'; return; }
            try {
                const res = await fetch('/api/master-recovery/audit?limit=50', { headers: { 'X-Developer-Password': pwd } });
                const data = await res.json();
                if (!res.ok || !data.success) {
                    statusEl.style.color = '#F87171';
                    statusEl.innerText = data.error || 'Access denied.';
                    return;
                }
                document.getElementById('masterRecoveryThead').innerHTML = '<tr><th style=""padding:10px;"">Time</th><th style=""padding:10px;"">Machine ID</th><th style=""padding:10px;"">Action</th><th style=""padding:10px;"">IP</th><th style=""padding:10px;"" colspan=""2"">Details</th></tr>';
                document.getElementById('masterRecoveryTbody').innerHTML = (data.logs || []).map(l => `<tr style=""border-bottom:1px solid var(--border-color);"">
                    <td style=""padding:10px; color:#94A3B8;"">${formatDate(l.createdAtUtc)}</td>
                    <td style=""padding:10px; font-family:monospace; color:#38BDF8;"">${escapeHtml(l.machineId)}</td>
                    <td style=""padding:10px; font-weight:700;"">${escapeHtml(l.action)}</td>
                    <td style=""padding:10px; color:#94A3B8;"">${escapeHtml(l.clientIp || '-')}</td>
                    <td style=""padding:10px;"" colspan=""2"">${escapeHtml(l.details || '')}</td>
                </tr>`).join('') || '<tr><td colspan=""6"" style=""padding:20px; text-align:center; color:var(--text-muted);"">No audit records yet.</td></tr>';
                statusEl.style.color = '#34D399';
                statusEl.innerText = `Loaded ${data.count} audit entry(ies).`;
            } catch (err) {
                statusEl.style.color = '#F87171';
                statusEl.innerText = 'Error: ' + err.message;
            }
        }

        // Android License Hub Test Alert
        async function sendTestAndroidAlert() {
            try {
                const res = await fetch('/api/license/alerts/test', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({})
                });
                const result = await res.json();
                alert(result.success ? '🔔 Test notification sent to Android License Hub!' : '❌ Failed to queue test alert.');
            } catch (err) {
                alert('❌ Error: ' + err.message);
            }
        }

        // Auto-refresh every 3.5 seconds for instant real-time live monitoring
        loadClients();
        updateResetBadge();
        setInterval(loadClients, 3500);
        setInterval(updateResetBadge, 7000);
    </script>
</body>
</html>
";
}