using ModelContracts.Models;
using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Repositories.Interfaces;

namespace ServiceScheduler.Api.Repositories;

public class VehicleRepository(ServiceSchedulerDbContext context)
    : BaseRepository<Vehicle>(context), IVehicleRepository;
