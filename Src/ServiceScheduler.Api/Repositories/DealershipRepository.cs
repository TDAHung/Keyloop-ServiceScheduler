using ModelContracts.Models;
using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Repositories.Interfaces;

namespace ServiceScheduler.Api.Repositories;

public class DealershipRepository(ServiceSchedulerDbContext context)
    : BaseRepository<Dealership>(context), IDealershipRepository;
