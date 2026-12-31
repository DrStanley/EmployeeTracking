using EmployeeTracking.API.Controllers;
using EmployeeTracking.Application.DTOs;
using EmployeeTracking.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EmployeeTracking.Tests.Unit.Api
{
    public class HealthControllerTests
    {
        [Fact]
        public async Task Get_ReturnsOk_WhenDatabaseCanConnect()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            await using var db = new AppDbContext(options);
            var controller = new HealthController(db, NullLogger<HealthController>.Instance);

            var result = await controller.Get(CancellationToken.None);

            var ok = result.Should().BeOfType<OkObjectResult>().Subject;
            var body = ok.Value.Should().BeOfType<HealthResponse>().Subject;
            body.Status.Should().Be("ok");
            body.Api.Should().Be("ok");
            body.Database.Should().Be("ok");
            body.PendingMigrations.Should().Be(0);
        }

        [Fact]
        public async Task Get_ReturnsServiceUnavailable_WhenDatabaseCannotConnect()
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer("Server=127.0.0.1,1;Database=none;User Id=x;Password=x;Connect Timeout=1;TrustServerCertificate=True;Encrypt=False")
                .Options;

            await using var db = new AppDbContext(options);
            var controller = new HealthController(db, NullLogger<HealthController>.Instance);

            var result = await controller.Get(CancellationToken.None);

            var unavailable = result.Should().BeOfType<ObjectResult>().Subject;
            unavailable.StatusCode.Should().Be(503);
            var body = unavailable.Value.Should().BeOfType<HealthResponse>().Subject;
            body.Status.Should().Be("degraded");
            body.Api.Should().Be("ok");
            body.Database.Should().Be("unavailable");
        }
    }
}
