using ServiceScheduler.Api.Data;
using ServiceScheduler.Api.Models;
using ServiceScheduler.Api.Repositories.Interfaces;

namespace ServiceScheduler.Api.Repositories;

public class CustomerRepository(ServiceSchedulerDbContext context)
    : BaseRepository<Customer>(context), ICustomerRepository;
