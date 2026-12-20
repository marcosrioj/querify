namespace Querify.Common.EntityFramework.Core.SoftDelete.Abstractions;

public interface ISoftDelete
{
    bool IsDeleted { get; set; }
}
