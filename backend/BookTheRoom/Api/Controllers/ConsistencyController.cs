using Application.Consistency;
using Core.Enums;
using Infrastructure.Consistency;
using Shared.Messaging.RabbitMq;

namespace Api.Controllers
{
    /// <summary>The "Consistency" page of the admin panel.</summary>
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = UserRole.Admin)]
    public class ConsistencyController(
        IConsistencyService consistency,
        IConsistencyAuditor auditor,
        QueueInspector queues,
        FaultInjector faults,
        IHostEnvironment environment,
        ILogger<ConsistencyController> logger) : ControllerBase
    {
        [HttpGet]
        public async Task<IActionResult> Get(CancellationToken token)
        {
            var overview = await consistency.GetOverviewAsync(token);
            List<QueueState>? queueStates = null;

            try
            {
                queueStates = await queues.GetStateAsync(token);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The page must work especially when the broker doesn't.
                logger.LogWarning("The state of the queues is not available: {Error}", ex.Message);
            }

            return Ok(new { overview, queues = queueStates, faultsEnabled = environment.IsDevelopment() });
        }

        [HttpPost("audit")]
        public async Task<IActionResult> Audit(CancellationToken token)
        {
            await auditor.RequestAuditAsync(token);
            await auditor.AuditPaymentsAsync(token);
            return Accepted();
        }

        [HttpPost("{id:int}/repair/{repair}")]
        public async Task<IActionResult> Apply(int id, string repair, CancellationToken token)
        {
            if (!Enum.TryParse<DiscrepancyAction>(repair, out var action) || !Enum.IsDefined(action))
                return BadRequest(new { message = "Unknown action." });

            var error = await consistency.ApplyAsync(id, action, User.Identity?.Name ?? "admin", token);

            return error is null ? NoContent() : Conflict(new { message = error });
        }

        [HttpPost("{id:int}/analysis")]
        [EnableRateLimiting("Assistant")]
        public async Task<IActionResult> Analyse(int id, CancellationToken token) =>
            await consistency.AnalyseAsync(id, token) ? NoContent() : Conflict(new { message = "This discrepancy has already been dealt with." });

        [HttpPost("queues/{name}/retry")]
        public async Task<IActionResult> RetryDead(string name, CancellationToken token) =>
            await queues.RetryDeadAsync(name, token) is int count ? Ok(new { count }) : NotFound(new { message = "There is no such queue." });

        [HttpDelete("queues/{name}/dead")]
        public async Task<IActionResult> DeleteDead(string name, CancellationToken token) =>
            await queues.DeleteDeadAsync(name, token) is int count ? Ok(new { count }) : NotFound(new { message = "There is no such queue." });

        [HttpPost("faults/{fault}")]
        public async Task<IActionResult> Break(string fault, [FromQuery] int orderId, CancellationToken token)
        {
            if (!environment.IsDevelopment()) return NotFound();

            var done = true;

            switch (fault)
            {
                case "lose-order": done = await faults.LoseOrderAsync(orderId, token); break;
                case "close-silently": done = await faults.CloseSilentlyAsync(orderId, token); break;
                case "book-silently": done = await faults.BookSilentlyAsync(token); break;
                case "broken-message": await faults.SendBrokenMessageAsync(token); break;
                case "cleanup": await faults.RemoveDemoBookingsAsync(token); break;
                default: return NotFound(new { message = "Unknown fault." });
            }

            return done ? NoContent() : Conflict(new { message = "There is no suitable booking for this fault." });
        }
    }
}
