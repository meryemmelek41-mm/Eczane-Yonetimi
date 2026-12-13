namespace Eczane.Core;

public interface IModuleService
{
    string ModuleTitle { get; }
    int CountRecords();
    string BuildSummary();
}

public interface ICodeDeletable
{
    void Delete(string? code);
}

public abstract class ModuleServiceBase(Database database) : IModuleService
{
    protected Database Database { get; } = database;

    public abstract string ModuleTitle { get; }

    public abstract int CountRecords();

    public virtual string BuildSummary() => $"{ModuleTitle}: {CountRecords()} kayıt";
}
