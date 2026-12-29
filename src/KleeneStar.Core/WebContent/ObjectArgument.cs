using System.Collections.Generic;

namespace KleeneStar.Core.WebContent
{
    /// <summary>
    /// The type of an argument an object is created with.
    /// </summary>
    public enum ObjectArgumentType
    {
        /// <summary>
        /// A text.
        /// </summary>
        Text,

        /// <summary>
        /// True or false.
        /// </summary>
        Flag,

        /// <summary>
        /// A list of texts.
        /// </summary>
        List
    }

    /// <summary>
    /// An argument a kind takes besides what every object has.
    /// </summary>
    /// <param name="Name">The name.</param>
    /// <param name="Type">The type.</param>
    /// <param name="Description">What it means, in English.</param>
    /// <param name="Required">Whether it has to be given.</param>
    /// <param name="Options">The values it takes, or <see langword="null"/> for any.</param>
    public sealed record ObjectArgument(string Name, ObjectArgumentType Type, string Description, bool Required = false, IReadOnlyList<string> Options = null);

    /// <summary>
    /// The arguments a caller gave.
    /// </summary>
    public interface IObjectArguments
    {
        /// <summary>
        /// Reads a text.
        /// </summary>
        /// <param name="name">The argument.</param>
        /// <returns>The text, or <see langword="null"/> when it was not given.</returns>
        string Text(string name);

        /// <summary>
        /// Reads a switch.
        /// </summary>
        /// <param name="name">The argument.</param>
        /// <param name="fallback">The value when it was not given.</param>
        /// <returns>The value.</returns>
        bool Flag(string name, bool fallback = false);

        /// <summary>
        /// Reads a list of texts.
        /// </summary>
        /// <param name="name">The argument.</param>
        /// <returns>The texts, without blanks and duplicates; empty when it was not given.</returns>
        IReadOnlyList<string> List(string name);
    }
}
