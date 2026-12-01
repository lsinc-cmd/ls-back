using LsBack.Domain.Users;
using LsBack.Infrastructure.Postgres.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace LsBack.UnitTests.Persistence;

public class UserModelTests
{
    private static IEntityType UserEntityType()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Port=5432;Database=lsback;Username=lsback;Password=local_dev_password")
            .Options;

        using var dbContext = new AppDbContext(options);
        var entityType = dbContext.Model.FindEntityType(typeof(User));

        Assert.NotNull(entityType);

        return entityType;
    }

    [Fact]
    public void User_maps_to_users_table()
    {
        var entityType = UserEntityType();

        Assert.Equal("users", entityType.GetTableName());
    }

    [Theory]
    [InlineData(nameof(User.Id), "id")]
    [InlineData(nameof(User.Name), "name")]
    [InlineData(nameof(User.Email), "email")]
    [InlineData(nameof(User.PasswordHash), "password_hash")]
    [InlineData(nameof(User.EmailVerifiedAt), "email_verified_at")]
    [InlineData(nameof(User.CreatedAt), "created_at")]
    [InlineData(nameof(User.UpdatedAt), "updated_at")]
    public void User_property_maps_to_expected_column(string propertyName, string columnName)
    {
        var entityType = UserEntityType();
        var property = entityType.FindProperty(propertyName);

        Assert.NotNull(property);
        Assert.Equal(columnName, property.GetColumnName());
    }

    [Theory]
    [InlineData(nameof(User.Name), 200)]
    [InlineData(nameof(User.Email), 320)]
    [InlineData(nameof(User.PasswordHash), 255)]
    public void User_text_property_has_expected_max_length(string propertyName, int maxLength)
    {
        var entityType = UserEntityType();
        var property = entityType.FindProperty(propertyName);

        Assert.NotNull(property);
        Assert.Equal(maxLength, property.GetMaxLength());
    }

    [Theory]
    [InlineData(nameof(User.Id), "uuid")]
    [InlineData(nameof(User.Name), "character varying(200)")]
    [InlineData(nameof(User.Email), "character varying(320)")]
    [InlineData(nameof(User.PasswordHash), "character varying(255)")]
    [InlineData(nameof(User.EmailVerifiedAt), "timestamp with time zone")]
    [InlineData(nameof(User.CreatedAt), "timestamp with time zone")]
    [InlineData(nameof(User.UpdatedAt), "timestamp with time zone")]
    public void User_property_has_expected_column_type(string propertyName, string columnType)
    {
        var entityType = UserEntityType();
        var property = entityType.FindProperty(propertyName);

        Assert.NotNull(property);
        Assert.Equal(columnType, property.GetColumnType());
    }

    [Fact]
    public void Email_has_unique_index()
    {
        var entityType = UserEntityType();

        var index = entityType.GetIndexes().Single(index => index.GetDatabaseName() == "ux_users_email");

        Assert.True(index.IsUnique);
        Assert.Equal(nameof(User.Email), Assert.Single(index.Properties).Name);
    }

    [Theory]
    [InlineData(nameof(User.Id), true)]
    [InlineData(nameof(User.Name), true)]
    [InlineData(nameof(User.Email), true)]
    [InlineData(nameof(User.PasswordHash), true)]
    [InlineData(nameof(User.EmailVerifiedAt), false)]
    [InlineData(nameof(User.CreatedAt), true)]
    [InlineData(nameof(User.UpdatedAt), true)]
    public void User_property_has_expected_required_flag(string propertyName, bool required)
    {
        var entityType = UserEntityType();
        var property = entityType.FindProperty(propertyName);

        Assert.NotNull(property);
        Assert.Equal(required, !property.IsNullable);
    }

    [Fact]
    public void Id_has_gen_random_uuid_default()
    {
        var entityType = UserEntityType();
        var property = entityType.FindProperty(nameof(User.Id));

        Assert.NotNull(property);
        Assert.Equal("gen_random_uuid()", property.GetDefaultValueSql());
    }

    [Theory]
    [InlineData(nameof(User.CreatedAt))]
    [InlineData(nameof(User.UpdatedAt))]
    public void Timestamp_has_now_default(string propertyName)
    {
        var entityType = UserEntityType();
        var property = entityType.FindProperty(propertyName);

        Assert.NotNull(property);
        Assert.Equal("now()", property.GetDefaultValueSql());
    }
}
