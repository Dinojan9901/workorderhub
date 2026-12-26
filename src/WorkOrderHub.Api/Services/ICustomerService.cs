using WorkOrderHub.Api.Contracts;

namespace WorkOrderHub.Api.Services;

public interface ICustomerService
{
    Task<List<CustomerResponse>> ListAsync(CancellationToken cancellationToken);
    Task<CustomerResponse> GetAsync(int id, CancellationToken cancellationToken);
    Task<CustomerResponse> CreateAsync(CustomerRequest request, CancellationToken cancellationToken);
    Task<CustomerResponse> UpdateAsync(int id, CustomerRequest request, CancellationToken cancellationToken);
}
