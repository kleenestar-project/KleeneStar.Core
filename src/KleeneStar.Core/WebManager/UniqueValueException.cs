using System;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The refusal of a value another object already has in a unique field. Nothing was written.
    /// </summary>
    /// <param name="fieldName">The field as it is shown.</param>
    public sealed class UniqueValueException(string fieldName)
        : InvalidOperationException($"The value of the field '{fieldName}' is already used by another object.")
    {
        /// <summary>
        /// Gets the field as it is shown.
        /// </summary>
        public string FieldName { get; } = fieldName;
    }
}
