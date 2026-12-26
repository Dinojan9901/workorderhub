using WorkOrderHub.Api.Contracts;

namespace WorkOrderHub.Api.Services;

public interface IPartService
{
    Task<List<PartResponse>> ListAsync(CancellationToken cancellationToken);
    Task<PartResponse> GetAsync(int id, CancellationToken cancellationToken);
    Task<PartResponse> CreateAsync(PartRequest request, CancellationToken cancellationToken);
    Task<PartResponse> UpdateAsync(int id, PartRequest request, CancellationToken cancellationToken);
}
