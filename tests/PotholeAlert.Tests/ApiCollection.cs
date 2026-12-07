namespace PotholeAlert.Tests;

// xUnit normally runs test classes in parallel. Our tests share ONE database, so parallel runs
// would delete each other's data. Putting every endpoint test class in this "collection" makes them
// run one after another, and tells xUnit to create ONE ApiFactory and share it.
[CollectionDefinition("Api")]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    // Intentionally empty. The attribute and the interface above are the whole point.
}