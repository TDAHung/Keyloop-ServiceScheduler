using ModelContracts.Models;
using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Repositories.Interfaces;

namespace ServiceScheduler.Api.Repositories;

public class ServiceTypeRepository(ServiceSchedulerDbContext context)
    : BaseRepository<ServiceType>(context), IServiceTypeRepository;
