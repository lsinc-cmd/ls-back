using LsBack.Application.Auth.Abstractions;

namespace LsBack.UnitTests.Auth.Fakes;

public sealed class FakeVerificationCodeGenerator : IVerificationCodeGenerator
{
    private readonly Queue<string> _codes = new();

    public FakeVerificationCodeGenerator(params string[] codes)
    {
        foreach (var code in codes)
        {
            _codes.Enqueue(code);
        }
    }

    public string Generate()
    {
        return _codes.Count > 0 ? _codes.Dequeue() : "123456";
    }
}
