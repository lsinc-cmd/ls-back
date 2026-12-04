namespace LsBack.Application.Auth.Abstractions;

public interface IVerificationCodeGenerator
{
    string Generate();
}
