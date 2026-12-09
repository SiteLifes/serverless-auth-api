using Api.Infrastructure.Contract;
using Api.Infrastructure.Extensions;
using Domain.Services;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace Api.Endpoints.V1.Register;

public class ValidateOtp : IEndpoint
{
    private static async Task<IResult> Handler(
        [FromBody] ValidateOtpForRegister request,
        [FromServices] IAuthService authService,
        [FromServices] IValidator<ValidateOtpForRegister> validator,
        CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(request, cancellationToken);
        if (!validationResult.IsValid)
            return Results.BadRequest(validationResult.ToDictionary());

        var result = request.RequireIssuedOtp
            ? await authService.VerifyRegistrationOtpAsync(request.Key, request.Otp, cancellationToken)
            : await authService.VerifyOtpAsync(request.Key, request.Otp, cancellationToken);
        if (result.IsLocked)
        {
            return Results.Problem(new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Çok fazla hatalı OTP denemesi.",
                Detail = "Lütfen kısa bir süre sonra yeniden OTP isteyiniz."
            });
        }

        if (!result.IsSuccess)
        {
            return Results.NotFound();
        }

        var userId = await authService.FindUserByPhone(request.Key, cancellationToken);
        if (!request.AllowExistingUser && !string.IsNullOrEmpty(userId))
        {
            return Results.NotFound();
        }

        return Results.NoContent();
    }

    public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder endpoints)
    {
        return endpoints.MapPost("v1/register/validate-otp", Handler)
            .Produces204()
            .WithTags("Register");
    }

    public record ValidateOtpForRegister(
        string Key,
        string Otp,
        bool RequireIssuedOtp = false,
        bool AllowExistingUser = false);

    public class ValidateOtpForRegisterValidator : AbstractValidator<ValidateOtpForRegister>
    {
        public ValidateOtpForRegisterValidator()
        {
            RuleFor(q => q.Key).NotEmpty();
            RuleFor(q => q.Otp).NotEmpty();
        }
    }
}
