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
    public class SupportTicketDashboardController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public SupportTicketDashboardController(ApplicationDbContext context)
        {
            _context = context;
        }
        [HttpGet]
        public async Task<ActionResult<IEnumerable<TicketDto>>> GetTickets(
            [FromQuery] string? status = null,
            [FromQuery] string? priority = null,
            [FromQuery] int? agentId = null)
        {
            try
            {
                var query = _context.Tickets
                    .Include(t => t.AssignedToAgent)
                    .AsQueryable();

                // Apply filters
                if (!string.IsNullOrEmpty(status) && Enum.TryParse<TicketStatus>(status, true, out var statusEnum))
                {
                    query = query.Where(t => t.Status == statusEnum);
                }

                if (!string.IsNullOrEmpty(priority) && Enum.TryParse<TicketPriority>(priority, true, out var priorityEnum))
                {
                    query = query.Where(t => t.Priority == priorityEnum);
                }

                if (agentId.HasValue)
                {
                    query = query.Where(t => t.AssignedToAgentId == agentId.Value);
                }

                var tickets = await query
                    .OrderByDescending(t => t.CreatedAt)
                    .Select(t => new TicketDto
                    {
                        Id = t.Id,
                        Title = t.Title,
                        Description = t.Description,
                        Status = t.Status.ToString(),
                        Priority = t.Priority.ToString(),
                        AssignedToAgentId = t.AssignedToAgentId,
                        AssignedToAgentName = t.AssignedToAgent != null ? t.AssignedToAgent.Name : null,
                        CreatedAt = t.CreatedAt,
                        UpdatedAt = t.UpdatedAt,
                        CreatedBy = t.CreatedBy
                    })
                    .ToListAsync();

                return Ok(tickets);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "An error occurred while retrieving tickets.", error = ex.Message });
            }
        }

        // GET: api/tickets/5
        [HttpGet("{id}")]
        public async Task<ActionResult<TicketDto>> GetTicket(int id)
        {
            try
            {
                var ticket = await _context.Tickets
                    .Include(t => t.AssignedToAgent)
                    .FirstOrDefaultAsync(t => t.Id == id);

                if (ticket == null)
                {
                    return NotFound(new { message = $"Ticket with ID {id} not found." });
                }

                var ticketDto = new TicketDto
                {
                    Id = ticket.Id,
                    Title = ticket.Title,
                    Description = ticket.Description,
                    Status = ticket.Status.ToString(),
                    Priority = ticket.Priority.ToString(),
                    AssignedToAgentId = ticket.AssignedToAgentId,
                    AssignedToAgentName = ticket.AssignedToAgent?.Name,
                    CreatedAt = ticket.CreatedAt,
                    UpdatedAt = ticket.UpdatedAt,
                    CreatedBy = ticket.CreatedBy
                };

                return Ok(ticketDto);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "An error occurred while retrieving the ticket.", error = ex.Message });
            }
        }

        // POST: api/tickets
        [HttpPost]
        public async Task<ActionResult<TicketDto>> CreateTicket(CreateTicketDto createDto)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(createDto.Title))
                {
                    return BadRequest(new { message = "Title is required." });
                }

                if (string.IsNullOrWhiteSpace(createDto.Description))
                {
                    return BadRequest(new { message = "Description is required." });
                }

                if (!Enum.TryParse<TicketPriority>(createDto.Priority, true, out var priority))
                {
                    return BadRequest(new { message = "Invalid priority value." });
                }

                // Validate agent if assigned
                if (createDto.AssignedToAgentId.HasValue)
                {
                    var agentExists = await _context.Agents.AnyAsync(a => a.Id == createDto.AssignedToAgentId.Value);
                    if (!agentExists)
                    {
                        return BadRequest(new { message = "Assigned agent not found." });
                    }
                }

                var ticket = new Ticket
                {
                    Title = createDto.Title,
                    Description = createDto.Description,
                    Priority = priority,
                    Status = TicketStatus.Open,
                    AssignedToAgentId = createDto.AssignedToAgentId,
                    CreatedBy = "System", // In production, get from authentication
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _context.Tickets.Add(ticket);
                await _context.SaveChangesAsync();

                // Load the agent for the response
                await _context.Entry(ticket).Reference(t => t.AssignedToAgent).LoadAsync();

                var ticketDto = new TicketDto
                {
                    Id = ticket.Id,
                    Title = ticket.Title,
                    Description = ticket.Description,
                    Status = ticket.Status.ToString(),
                    Priority = ticket.Priority.ToString(),
                    AssignedToAgentId = ticket.AssignedToAgentId,
                    AssignedToAgentName = ticket.AssignedToAgent?.Name,
                    CreatedAt = ticket.CreatedAt,
                    UpdatedAt = ticket.UpdatedAt,
                    CreatedBy = ticket.CreatedBy
                };


                return CreatedAtAction(nameof(GetTicket), new { id = ticket.Id }, ticketDto);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "An error occurred while creating the ticket.", error = ex.Message });
            }
        }

        // PUT: api/tickets/5
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateTicket(int id, UpdateTicketDto updateDto)
        {
            try
            {
                var ticket = await _context.Tickets
                    .Include(t => t.AssignedToAgent)
                    .FirstOrDefaultAsync(t => t.Id == id);

                if (ticket == null)
                {
                    return NotFound(new { message = $"Ticket with ID {id} not found." });
                }

                // Update fields if provided
                if (!string.IsNullOrWhiteSpace(updateDto.Title))
                {
                    ticket.Title = updateDto.Title;
                }

                if (!string.IsNullOrWhiteSpace(updateDto.Description))
                {
                    ticket.Description = updateDto.Description;
                }

                if (!string.IsNullOrWhiteSpace(updateDto.Status))
                {
                    if (Enum.TryParse<TicketStatus>(updateDto.Status, true, out var status))
                    {
                        ticket.Status = status;
                    }
                    else
                    {
                        return BadRequest(new { message = "Invalid status value." });
                    }
                }

                if (!string.IsNullOrWhiteSpace(updateDto.Priority))
                {
                    if (Enum.TryParse<TicketPriority>(updateDto.Priority, true, out var priority))
                    {
                        ticket.Priority = priority;
                    }
                    else
                    {
                        return BadRequest(new { message = "Invalid priority value." });
                    }
                }

                if (updateDto.AssignedToAgentId.HasValue)
                {
                    var agentExists = await _context.Agents.AnyAsync(a => a.Id == updateDto.AssignedToAgentId.Value);
                    if (!agentExists)
                    {
                        return BadRequest(new { message = "Assigned agent not found." });
                    }
                    ticket.AssignedToAgentId = updateDto.AssignedToAgentId.Value;
                }

                ticket.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                var ticketDto = new TicketDto
                {
                    Id = ticket.Id,
                    Title = ticket.Title,
                    Description = ticket.Description,
                    Status = ticket.Status.ToString(),
                    Priority = ticket.Priority.ToString(),
                    AssignedToAgentId = ticket.AssignedToAgentId,
                    AssignedToAgentName = ticket.AssignedToAgent?.Name,
                    CreatedAt = ticket.CreatedAt,
                    UpdatedAt = ticket.UpdatedAt,
                    CreatedBy = ticket.CreatedBy
                };

                return Ok(ticketDto);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "An error occurred while updating the ticket.", error = ex.Message });
            }
        }

        // DELETE: api/tickets/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteTicket(int id)
        {
            try
            {
                var ticket = await _context.Tickets.FindAsync(id);

                if (ticket == null)
                {
                    return NotFound(new { message = $"Ticket with ID {id} not found." });
                }

                _context.Tickets.Remove(ticket);
                await _context.SaveChangesAsync();

                return NoContent();
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "An error occurred while deleting the ticket.", error = ex.Message });
            }
        }
    }
}
