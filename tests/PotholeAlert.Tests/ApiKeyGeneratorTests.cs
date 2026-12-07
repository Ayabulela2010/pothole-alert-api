using PotholeAlert.Api.Security;

namespace PotholeAlert.Tests;

public class ApiKeyGeneratorTests
{
    [Fact]
    public void Generate_ProducesKeyWithMarkerAndExpectedLength()
    {
        var generated = ApiKeyGenerator.Generate();

        Assert.StartsWith("pk_", generated.Key);
        // "pk_" (3 characters) + 43 characters from 32 random bytes = 46.
        Assert.Equal(46, generated.Key.Length);
    }

    [Fact]
    public void Generate_PrefixIsTheStartOfTheKey()
    {
        var generated = ApiKeyGenerator.Generate();

        Assert.Equal(12, generated.Prefix.Length);
        Assert.StartsWith(generated.Prefix, generated.Key);
    }

    [Fact]
    public void Generate_HashMatchesHashingTheKeyAgain()
    {
        var generated = ApiKeyGenerator.Generate();

        // A SHA-256 hash in hex is 64 characters, which is what the database column allows.
        Assert.Equal(64, generated.Hash.Length);
        Assert.Equal(generated.Hash, ApiKeyGenerator.Hash(generated.Key));
    }

    [Fact]
    public void Generate_ProducesDifferentKeysEachTime()
    {
        var first = ApiKeyGenerator.Generate();
        var second = ApiKeyGenerator.Generate();

        Assert.NotEqual(first.Key, second.Key);
        Assert.NotEqual(first.Hash, second.Hash);
    }

    [Fact]
    public void Hash_GivesTheSameResultForTheSameInput()
    {
        Assert.Equal(ApiKeyGenerator.Hash("pk_example"), ApiKeyGenerator.Hash("pk_example"));
    }

    [Fact]
    public void Hash_GivesDifferentResultsForDifferentInputs()
    {
        // Changing a single character must change the hash completely.
        Assert.NotEqual(ApiKeyGenerator.Hash("pk_example"), ApiKeyGenerator.Hash("pk_exampld"));
    }
}