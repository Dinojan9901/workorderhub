namespace WorkOrderHub.Api.Domain;

public interface IWorkOrderStatusRules
{
    bool CanMove(WorkOrderStatus from, WorkOrderStatus to);
}
