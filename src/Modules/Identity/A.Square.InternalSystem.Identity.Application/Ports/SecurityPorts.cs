namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

public interface ISecureTokenGenerator
{
    string Generate();
    string Hash(string token);
}

public interface ISessionTokenProvider
{
    (string Token, string TokenHash) Create();
    string Hash(string token);
}

public interface IMfaSecretProtector
{
    string Protect(byte[] secret);
    byte[] Unprotect(string protectedSecret);
}

public interface ITotpProvider
{
    byte[] CreateSecret();
    string FormatSecret(byte[] secret);
    bool Verify(byte[] secret, string code, DateTimeOffset now);
}

public interface IMachineClientCredentialVerifier
{
    string Hash(string secret);
    bool Verify(string secret, string secretHash);
}
