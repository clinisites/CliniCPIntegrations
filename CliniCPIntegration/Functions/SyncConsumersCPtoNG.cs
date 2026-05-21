using System;
using System.Data;
using CliniCPIntegration.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MySqlConnector;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace CliniCPIntegration.Functions;

public class SyncConsumersCPtoNG
{
    private readonly ILogger _logger;
    private readonly MySqlDataHelper _helper;
    private readonly IConfiguration _config;

    public SyncConsumersCPtoNG(ILoggerFactory loggerFactory, MySqlDataHelper helper, IConfiguration config)
    {
        _logger = loggerFactory.CreateLogger<Function1>();
        _helper = helper;
        _config = config;
    }

    [Function("SyncConsumersCPtoNG")]
    public async Task Run([TimerTrigger("0 0 * * * *")] TimerInfo myTimer)
    {
        _logger.LogInformation("C# Timer trigger function executed at: {executionTime}", DateTime.Now);

        var tenants = _config.GetSection("Tenants").GetChildren().Select(x => x.Key);
        _logger.LogInformation("Tenants found: {list}", string.Join(",", tenants));

        foreach (var tenantId in tenants)
        {
            _logger.LogInformation("Starting patient sync for tenant: {tenant}", tenantId);

            await SyncTenantChanges(tenantId);

            _logger.LogInformation("Completed patient sync for tenant: {tenant}", tenantId);
        }
    }
    private async Task SyncTenantChanges(string tenantId)
    {
        try
        {
            var dt = await _helper.ExecuteStoredProcToDataTableAsync(tenantId, "patients_not_synched", null);
            if (dt.Rows.Count == 0)
            {
                _logger.LogInformation("No pending patients for tenant {tenant}", tenantId);
                return;
            }
            foreach (DataRow row in dt.Rows)
            {
                string patientId = row["patient_id"]?.ToString() ?? string.Empty;
                try
                {
                    // -----------------------------
                    // 1) Build dictionary for master
                    // -----------------------------
                    var dict = _helper.RowToDictionary(row);
                    dict.Add("cp_id", row["patient_id"]);
                    dict.Add("source", tenantId);
                    dict.Remove("patient_id");
                    dict.Remove("synched_to_ng");
                    dict.Remove("synched_to_ng");
                    // -----------------------------
                    // 2) UPSERT into MASTER DB
                    // -----------------------------
                    await _helper.UpsertDynamicAsync("Master", "cp_sync_consumers", dict, "ng_id");
                    _logger.LogInformation("Master sync OK for tenant {tenant}, patient_id {id}", tenantId, patientId);
                    // -----------------------------
                    // 3) WRITE BACK to tenant
                    // -----------------------------
                    await _helper.MarkRecordSyncedAsync(tenantId, "patients", "patient_id", row["patient_id"]);
                    _logger.LogInformation("Writeback OK for tenant {tenant}, patient_id {id}", tenantId, patientId);
                }
                catch (Exception exRow)
                {
                    _logger.LogError(exRow, "Sync FAILED for tenant {tenant}, patient_id {id}", tenantId, patientId);
                    try
                    {
                        await _helper.ExecuteNonQueryAsync(tenantId,
                            @"UPDATE patients
                          SET cp_to_ng_sync_response = @resp
                          WHERE patient_id = @id",
                        new[]
                            {
                            new MySqlParameter("@resp", $"error: {exRow.Message}"),
                            new MySqlParameter("@id", row["patient_id"])
                            }
                        );
                    }
                    catch (Exception exWB)
                    {
                        _logger.LogError(exWB, "FAILED to write error back to tenant {tenant} for patient {id}",
                            tenantId, patientId);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Stored procedure failed for tenant {tenant}", tenantId);
        }
    }
}