using GenericBank.Api.Models.Entities;
using GenericBank.Api.Repositories.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GenericBank.Api.Controllers;

[ApiController]
[Route("api/payment-team")]
[Authorize(Roles = UserRoles.PaymentTeam)]
public class PaymentTeamController : ControllerBase
{
    private readonly IAdminRepository _adminRepository;

    public PaymentTeamController(IAdminRepository adminRepository)
    {
        _adminRepository = adminRepository;
    }

    [HttpGet("remittances")]
    public async Task<IActionResult> GetRemittances() => Ok(await _adminRepository.GetRemittancesAsync());
}
