namespace GroceryStore.Domain.Common;

/// <summary>Thrown when a business rule is violated (e.g. selling price below purchase price, duplicate barcode).</summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}

/// <summary>Thrown when attempting to delete/modify an entity that has dependent transactions.</summary>
public class EntityInUseException : DomainException
{
    public EntityInUseException(string entityName, object key)
        : base($"{entityName} with key '{key}' cannot be deleted or modified because it has related transactions.")
    {
    }
}
