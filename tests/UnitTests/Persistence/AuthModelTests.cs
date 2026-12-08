using LsBack.Domain.Auth;
using LsBack.Domain.Users;
using LsBack.Infrastructure.Postgres.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace LsBack.UnitTests.Persistence;

public class AuthModelTests : IDisposable
{
    private readonly AppDbContext _dbContext;
    private readonly IEntityType _codeEntityType;
    private readonly IEntityType _tokenEntityType;

    public AuthModelTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=test")
            .Options;

        _dbContext = new AppDbContext(options);
        _codeEntityType = _dbContext.Model.FindEntityType(typeof(EmailVerificationCode))
            ?? throw new InvalidOperationException("EmailVerificationCode entity type is not configured.");
        _tokenEntityType = _dbContext.Model.FindEntityType(typeof(RefreshToken))
            ?? throw new InvalidOperationException("RefreshToken entity type is not configured.");
    }

    public void Dispose()
    {
        _dbContext.Dispose();
    }

    [Fact]
    public void EmailVerificationCode_maps_to_expected_table()
    {
        Assert.Equal("email_verification_codes", _codeEntityType.GetTableName());
    }

    [Fact]
    public void RefreshToken_maps_to_expected_table()
    {
        Assert.Equal("refresh_tokens", _tokenEntityType.GetTableName());
    }

    [Theory]
    [InlineData(nameof(EmailVerificationCode.Id), "id")]
    [InlineData(nameof(EmailVerificationCode.UserId), "user_id")]
    [InlineData(nameof(EmailVerificationCode.CodeHash), "code_hash")]
    [InlineData(nameof(EmailVerificationCode.Status), "status")]
    [InlineData(nameof(EmailVerificationCode.Attempts), "attempts")]
    [InlineData(nameof(EmailVerificationCode.CreatedAt), "created_at")]
    [InlineData(nameof(EmailVerificationCode.ExpiresAt), "expires_at")]
    [InlineData(nameof(EmailVerificationCode.UsedAt), "used_at")]
    public void EmailVerificationCode_property_maps_to_expected_column(string propertyName, string columnName)
    {
        var property = _codeEntityType.FindProperty(propertyName);

        Assert.NotNull(property);
        Assert.Equal(columnName, property.GetColumnName());
    }

    [Theory]
    [InlineData(nameof(RefreshToken.Id), "id")]
    [InlineData(nameof(RefreshToken.UserId), "user_id")]
    [InlineData(nameof(RefreshToken.TokenHash), "token_hash")]
    [InlineData(nameof(RefreshToken.CreatedAt), "created_at")]
    [InlineData(nameof(RefreshToken.ExpiresAt), "expires_at")]
    [InlineData(nameof(RefreshToken.RevokedAt), "revoked_at")]
    [InlineData(nameof(RefreshToken.ReplacedByTokenId), "replaced_by_token_id")]
    public void RefreshToken_property_maps_to_expected_column(string propertyName, string columnName)
    {
        var property = _tokenEntityType.FindProperty(propertyName);

        Assert.NotNull(property);
        Assert.Equal(columnName, property.GetColumnName());
    }

    [Theory]
    [InlineData(nameof(EmailVerificationCode.Id), "uuid")]
    [InlineData(nameof(EmailVerificationCode.UserId), "uuid")]
    [InlineData(nameof(EmailVerificationCode.CodeHash), "character varying(64)")]
    [InlineData(nameof(EmailVerificationCode.Status), "text")]
    [InlineData(nameof(EmailVerificationCode.Attempts), "integer")]
    [InlineData(nameof(EmailVerificationCode.CreatedAt), "timestamp with time zone")]
    [InlineData(nameof(EmailVerificationCode.ExpiresAt), "timestamp with time zone")]
    [InlineData(nameof(EmailVerificationCode.UsedAt), "timestamp with time zone")]
    public void EmailVerificationCode_property_has_expected_column_type(string propertyName, string columnType)
    {
        var property = _codeEntityType.FindProperty(propertyName);

        Assert.NotNull(property);
        Assert.Equal(columnType, property.GetColumnType());
    }

    [Theory]
    [InlineData(nameof(RefreshToken.Id), "uuid")]
    [InlineData(nameof(RefreshToken.UserId), "uuid")]
    [InlineData(nameof(RefreshToken.TokenHash), "character varying(64)")]
    [InlineData(nameof(RefreshToken.CreatedAt), "timestamp with time zone")]
    [InlineData(nameof(RefreshToken.ExpiresAt), "timestamp with time zone")]
    [InlineData(nameof(RefreshToken.RevokedAt), "timestamp with time zone")]
    [InlineData(nameof(RefreshToken.ReplacedByTokenId), "uuid")]
    public void RefreshToken_property_has_expected_column_type(string propertyName, string columnType)
    {
        var property = _tokenEntityType.FindProperty(propertyName);

        Assert.NotNull(property);
        Assert.Equal(columnType, property.GetColumnType());
    }

    [Theory]
    [InlineData(nameof(EmailVerificationCode.Id), true)]
    [InlineData(nameof(EmailVerificationCode.UserId), true)]
    [InlineData(nameof(EmailVerificationCode.CodeHash), true)]
    [InlineData(nameof(EmailVerificationCode.Status), true)]
    [InlineData(nameof(EmailVerificationCode.Attempts), true)]
    [InlineData(nameof(EmailVerificationCode.CreatedAt), true)]
    [InlineData(nameof(EmailVerificationCode.ExpiresAt), true)]
    [InlineData(nameof(EmailVerificationCode.UsedAt), false)]
    public void EmailVerificationCode_property_has_expected_required_flag(string propertyName, bool required)
    {
        var property = _codeEntityType.FindProperty(propertyName);

        Assert.NotNull(property);
        Assert.Equal(required, !property.IsNullable);
    }

    [Theory]
    [InlineData(nameof(RefreshToken.Id), true)]
    [InlineData(nameof(RefreshToken.UserId), true)]
    [InlineData(nameof(RefreshToken.TokenHash), true)]
    [InlineData(nameof(RefreshToken.CreatedAt), true)]
    [InlineData(nameof(RefreshToken.ExpiresAt), true)]
    [InlineData(nameof(RefreshToken.RevokedAt), false)]
    [InlineData(nameof(RefreshToken.ReplacedByTokenId), false)]
    public void RefreshToken_property_has_expected_required_flag(string propertyName, bool required)
    {
        var property = _tokenEntityType.FindProperty(propertyName);

        Assert.NotNull(property);
        Assert.Equal(required, !property.IsNullable);
    }

    [Theory]
    [InlineData(VerificationCodeStatus.Active, "active")]
    [InlineData(VerificationCodeStatus.Used, "used")]
    [InlineData(VerificationCodeStatus.Superseded, "superseded")]
    public void Status_is_stored_as_lowercase_text(VerificationCodeStatus status, string storedValue)
    {
        var property = _codeEntityType.FindProperty(nameof(EmailVerificationCode.Status));

        Assert.NotNull(property);

        var converter = property.GetValueConverter();

        Assert.NotNull(converter);
        Assert.Equal(storedValue, converter.ConvertToProvider(status));
        Assert.Equal(status, converter.ConvertFromProvider(storedValue));
    }

    [Fact]
    public void Active_code_has_unique_partial_index()
    {
        var index = _codeEntityType.GetIndexes()
            .Single(index => index.GetDatabaseName() == "ux_evc_one_active_per_user");

        Assert.True(index.IsUnique);
        Assert.Equal(nameof(EmailVerificationCode.UserId), Assert.Single(index.Properties).Name);
        Assert.Equal("status = 'active'", index.GetFilter());
    }

    [Fact]
    public void Code_has_user_created_index()
    {
        var index = _codeEntityType.GetIndexes()
            .Single(index => index.GetDatabaseName() == "ix_evc_user_created");

        Assert.False(index.IsUnique);
        Assert.Equal(
            [nameof(EmailVerificationCode.UserId), nameof(EmailVerificationCode.CreatedAt)],
            index.Properties.Select(property => property.Name));
    }

    [Fact]
    public void Token_hash_has_unique_index()
    {
        var index = _tokenEntityType.GetIndexes()
            .Single(index => index.GetDatabaseName() == "ux_refresh_tokens_token_hash");

        Assert.True(index.IsUnique);
        Assert.Equal(nameof(RefreshToken.TokenHash), Assert.Single(index.Properties).Name);
    }

    [Fact]
    public void RefreshToken_has_user_index()
    {
        var index = _tokenEntityType.GetIndexes()
            .Single(index => index.GetDatabaseName() == "ix_refresh_tokens_user");

        Assert.False(index.IsUnique);
        Assert.Equal(nameof(RefreshToken.UserId), Assert.Single(index.Properties).Name);
    }

    [Fact]
    public void EmailVerificationCode_has_user_foreign_key_with_cascade_delete()
    {
        var foreignKey = Assert.Single(_codeEntityType.GetForeignKeys());

        Assert.Equal(typeof(User), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Cascade, foreignKey.DeleteBehavior);
        Assert.Equal(nameof(EmailVerificationCode.UserId), Assert.Single(foreignKey.Properties).Name);
    }

    [Fact]
    public void RefreshToken_has_user_foreign_key_with_cascade_delete()
    {
        var foreignKey = Assert.Single(_tokenEntityType.GetForeignKeys());

        Assert.Equal(typeof(User), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Cascade, foreignKey.DeleteBehavior);
        Assert.Equal(nameof(RefreshToken.UserId), Assert.Single(foreignKey.Properties).Name);
    }

    [Fact]
    public void ReplacedByTokenId_is_not_a_foreign_key()
    {
        Assert.DoesNotContain(
            _tokenEntityType.GetForeignKeys(),
            foreignKey => foreignKey.Properties.Any(
                property => property.Name == nameof(RefreshToken.ReplacedByTokenId)));
    }

    [Fact]
    public void Id_columns_have_gen_random_uuid_default()
    {
        Assert.Equal(
            "gen_random_uuid()",
            _codeEntityType.FindProperty(nameof(EmailVerificationCode.Id))?.GetDefaultValueSql());
        Assert.Equal(
            "gen_random_uuid()",
            _tokenEntityType.FindProperty(nameof(RefreshToken.Id))?.GetDefaultValueSql());
    }

    [Fact]
    public void Status_and_attempts_have_database_defaults()
    {
        Assert.Equal(
            VerificationCodeStatus.Active,
            _codeEntityType.FindProperty(nameof(EmailVerificationCode.Status))?.GetDefaultValue());
        Assert.Equal(
            0,
            _codeEntityType.FindProperty(nameof(EmailVerificationCode.Attempts))?.GetDefaultValue());
    }

    [Fact]
    public void Status_has_allowed_values_check_constraint()
    {
        var designTimeModel = _dbContext.GetService<IDesignTimeModel>().Model;
        var codeEntityType = designTimeModel.FindEntityType(typeof(EmailVerificationCode));

        Assert.NotNull(codeEntityType);

        var constraint = Assert.Single(
            codeEntityType.GetCheckConstraints(),
            checkConstraint => checkConstraint.Name == "ck_evc_status");

        Assert.Equal("status IN ('active','used','superseded')", constraint.Sql);
    }

    [Fact]
    public void CreatedAt_columns_have_now_default()
    {
        Assert.Equal(
            "now()",
            _codeEntityType.FindProperty(nameof(EmailVerificationCode.CreatedAt))?.GetDefaultValueSql());
        Assert.Equal(
            "now()",
            _tokenEntityType.FindProperty(nameof(RefreshToken.CreatedAt))?.GetDefaultValueSql());
    }
}
