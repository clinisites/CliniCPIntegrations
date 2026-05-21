using System;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace CliniCPIntegration.Functions;

public class SyncConsumersNGtoCPs
{
    private readonly ILogger _logger;

    public SyncConsumersNGtoCPs(ILoggerFactory loggerFactory)
    {
        _logger = loggerFactory.CreateLogger<SyncConsumersNGtoCPs>();
    }

    [Function("SyncConsumersNGtoCPs")]
    public void Run([TimerTrigger("0 0 * * * *")] TimerInfo myTimer)
    {
        _logger.LogInformation("C# Timer trigger function executed at: {executionTime}", DateTime.Now);
        
        if (myTimer.ScheduleStatus is not null)
        {
            _logger.LogInformation("Next timer schedule at: {nextSchedule}", myTimer.ScheduleStatus.Next);
        }
    }
}