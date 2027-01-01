using WorkOrderHub.Api.Contracts;

namespace WorkOrderHub.Api.Services;

public interface IStockService
{
    Task<StockResponse> GetAsync(int partId, CancellationToken cancellationToken);
    Task<StockResponse> ReceiveAsync(int partId, ReceiveStockRequest request, CancellationToken cancellationToken);
    Task<List<JobPartResponse>> ListForJobAsync(int workOrderId, CancellationToken cancellationToken);
    Task<List<JobPartResponse>> ReserveAsync(
        int workOrderId, ReservePartRequest request, CancellationToken cancellationToken);

    // Adds the lines but does not save them. The caller saves them together with the new job status.
    Task ReleaseForJobAsync(int workOrderId, CancellationToken cancellationToken);
}
