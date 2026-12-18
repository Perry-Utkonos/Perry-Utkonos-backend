using Auth.Contracts;
using MediatR;

namespace Auth.Application;

public sealed class LoginHandler(IUserRepository users, IPasswordService passwords, IAuthSessions sessions)
    : IRequestHandler<LoginCommand, AuthResult>
{
    public async Task<AuthResult> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var username = AuthValidation.Username(request.Username);
        var password = AuthValidation.Password(request.Password, registration: false);
        var user = await users.FindByUsername(username.ToUpperInvariant(), cancellationToken);
        var verified = passwords.Verify(user, password);
        if (user is null || !verified)
            throw new AuthException(401, "Неверное имя пользователя или пароль.");
        return await sessions.Start(user, false, cancellationToken);
    }
}
