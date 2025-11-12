using DTOS;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using MODELS;

namespace Ticket_Dashboard_Server
{
    [Route("api/[controller]")]
    [ApiController]
    public class AgentsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public AgentsController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<AgentDto>>> GetAgents()
        {
            try
            {
                var agents = await _context.Agents
                    .Where(a => a.IsActive)
                    .Select(a => new AgentDto
                    {
                        Id = a.Id,
                        Name = a.Name,
                        Email = a.Email,
                        IsActive = a.IsActive
                    })
                    .ToListAsync();

                return Ok(agents);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "An error occurred while retrieving agents.", error = ex.Message });
            }
        }
    }
}
