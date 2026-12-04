using LsBack.Application.Auth.Abstractions;

namespace LsBack.UnitTests.Auth.Fakes;

public sealed class FakeRefreshTokenGenerator : IRefreshTokenGenerator
{
    private readonly Queue<string> _tokens = new();

    public FakeRefreshTokenGenerator(params string[] tokens)
    {
        foreach (var token in tokens)
        {
            _tokens.Enqueue(token);
        }
    }

    public string Generate()
    {
        return _tokens.Count > 0 ? _tokens.Dequeue() : Guid.NewGuid().ToString("N");
    }

    public string Hash(string token)
    {
        return $"token-hash:{token}";
    }
}
