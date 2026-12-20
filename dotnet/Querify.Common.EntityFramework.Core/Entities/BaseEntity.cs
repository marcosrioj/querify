using System.ComponentModel.DataAnnotations;
using Querify.Common.EntityFramework.Core.Audit.Entities;

namespace Querify.Common.EntityFramework.Core.Entities;

public class BaseEntity : AuditableEntity
{
    [Key] public Guid Id { get; set; }
}