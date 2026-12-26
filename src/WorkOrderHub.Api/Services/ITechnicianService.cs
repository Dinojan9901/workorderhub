using WorkOrderHub.Api.Contracts;

namespace WorkOrderHub.Api.Services;

public interface ITechnicianService
{
    Task<List<TechnicianResponse>> ListAsync(CancellationToken cancellationToken);
    Task<TechnicianResponse> GetAsync(int id, CancellationToken cancellationToken);
    Task<TechnicianResponse> CreateAsync(TechnicianRequest request, CancellationToken cancellationToken);
    Task<TechnicianResponse> UpdateAsync(int id, TechnicianRequest request, CancellationToken cancellationToken);
}
