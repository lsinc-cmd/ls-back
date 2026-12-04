using LsBack.Application.Auth.Abstractions;

namespace LsBack.UnitTests.Auth.Fakes;

public sealed class FakePasswordHasher : IPasswordHasher
{
    public List<(string Password, string Hash)> VerifyCalls { get; } = [];

    public string DummyHash => "dummy-hash";

    public string Hash(string password)
    {
        return $"hashed:{password}";
    }

    public bool Verify(string password, string hash)
    {
        VerifyCalls.Add((password, hash));

        return hash == Hash(password);
    }
}
