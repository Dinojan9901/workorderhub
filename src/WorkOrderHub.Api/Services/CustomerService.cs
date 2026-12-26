using Microsoft.EntityFrameworkCore;
using WorkOrderHub.Api.Contracts;
using WorkOrderHub.Api.Data;
using WorkOrderHub.Api.Domain;
using WorkOrderHub.Api.Errors;

namespace WorkOrderHub.Api.Services;

public class CustomerService(AppDbContext db) : ICustomerService
{
    public Task<List<CustomerResponse>> ListAsync(CancellationToken cancellationToken) =>
        db.Customers
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CustomerResponse(c.Id, c.Name, c.Phone, c.Address))
            .ToListAsync(cancellationToken);

    public async Task<CustomerResponse> GetAsync(int id, CancellationToken cancellationToken) =>
        ToResponse(await FindAsync(id, cancellationToken));

    public async Task<CustomerResponse> CreateAsync(CustomerRequest request, CancellationToken cancellationToken)
    {
        var customer = new Customer
        {
            Name = request.Name.Trim(),
            Phone = request.Phone.Trim(),
            Address = request.Address.Trim()
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(customer);
    }

    public async Task<CustomerResponse> UpdateAsync(
        int id, CustomerRequest request, CancellationToken cancellationToken)
    {
        var customer = await FindAsync(id, cancellationToken);
        customer.Name = request.Name.Trim();
        customer.Phone = request.Phone.Trim();
        customer.Address = request.Address.Trim();
        await db.SaveChangesAsync(cancellationToken);   // the change tracker writes the UPDATE
        return ToResponse(customer);
    }

    private async Task<Customer> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Customers.FindAsync([id], cancellationToken)
        ?? throw new NotFoundException($"Customer {id} does not exist.");

    private static CustomerResponse ToResponse(Customer c) => new(c.Id, c.Name, c.Phone, c.Address);
}
