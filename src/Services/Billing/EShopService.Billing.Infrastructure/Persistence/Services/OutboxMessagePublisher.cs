using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EShopService.Billing.Infrastructure.Persistence.Services;

internal sealed class OutboxMessagePublisher : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<OutboxMessagePublisher> _logger;

    public OutboxMessagePublisher(IServiceProvider serviceProvider, ILogger<OutboxMessagePublisher> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using (var scope = _serviceProvider.CreateScope())
                {
                    var dbContext = scope.ServiceProvider.GetRequiredService<BillingDbContext>();

                    // Get unpublished messages
                    var unpublishedMessages = await dbContext.OutboxMessages
                        .Where(om => om.PublishedAtUtc == null)
                        .ToListAsync(stoppingToken);

                    if (unpublishedMessages.Any())
                    {
                        // TODO: Publish to message bus (Event Bus, RabbitMQ, Service Bus, etc.)
                        _logger.LogInformation("Publishing {Count} outbox messages", unpublishedMessages.Count);

                        // Mark as published
                        foreach (var message in unpublishedMessages)
                        {
                            message.PublishedAtUtc = DateTimeOffset.UtcNow;
                        }

                        await dbContext.SaveChangesAsync(stoppingToken);
                    }
                }

                // Wait 5 seconds before next check
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Graceful shutdown
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error publishing outbox messages");
                // Wait before retry
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            }
        }
    }
}
