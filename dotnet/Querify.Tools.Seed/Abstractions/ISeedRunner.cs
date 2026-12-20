namespace Querify.Tools.Seed.Abstractions;

public interface ISeedRunner
{
    Task<int> Run();
}
