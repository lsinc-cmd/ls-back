namespace LsBack.Application.Auth.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string hash);

    string DummyHash { get; }
}
