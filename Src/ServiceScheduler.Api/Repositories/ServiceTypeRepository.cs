using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Models;
using ServiceScheduler.Api.Repositories.Interfaces;

namespace ServiceScheduler.Api.Repositories;

public class ServiceTypeRepository(ServiceSchedulerDbContext context)
    : BaseRepository<ServiceType>(context), IServiceTypeRepository;
