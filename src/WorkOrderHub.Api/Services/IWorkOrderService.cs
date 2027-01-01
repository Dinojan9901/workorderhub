using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Domain;

namespace WorkOrderHub.Api.Services;

public interface IWorkOrderService
{
    Task<PagedResponse<WorkOrderResponse>> ListAsync(
        WorkOrderStatus? status, int page, int pageSize, CancellationToken cancellationToken);
    Task<WorkOrderResponse> GetAsync(int id, CancellationToken cancellationToken);
    Task<HistoryResponse> GetHistoryAsync(int id, CancellationToken cancellationToken);
    Task<WorkOrderResponse> CreateAsync(CreateWorkOrderRequest request, CancellationToken cancellationToken);
    Task<WorkOrderResponse> AssignAsync(int id, AssignTechnicianRequest request, CancellationToken cancellationToken);
    Task<WorkOrderResponse> StartAsync(int id, CancellationToken cancellationToken);
    Task<WorkOrderResponse> CompleteAsync(int id, CancellationToken cancellationToken);
    Task<WorkOrderResponse> CancelAsync(int id, CancellationToken cancellationToken);
}
