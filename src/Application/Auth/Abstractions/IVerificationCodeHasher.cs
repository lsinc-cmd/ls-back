namespace LsBack.Application.Auth.Abstractions;

public interface IVerificationCodeHasher
{
    string Hash(string code);

    bool Verify(string code, string hash);
}
