using KleeneStar.Model.Entities;

namespace KleeneStar.Core.WebPermission
{
    /// <summary>
    /// Describes readers a file of an object reaches although they may not open the object in
    /// KleeneStar - because another application shows them the text the file stands in, as the
    /// customer portal shows a requester their request.
    /// </summary>
    /// <remarks>
    /// Every <b>public sealed</b> implementation with a public parameterless constructor of any
    /// plugin is found by the attachment manager, which asks it from
    /// <see cref="WebManager.IAttachmentManager.ReachesCaller"/> after the object itself refused
    /// the caller. An audience only ever opens a file, so it has to be narrow: it answers for the
    /// one file it is asked about, and only when the caller is shown that very file already.
    /// </remarks>
    public interface IAttachmentAudience
    {
        /// <summary>
        /// Gets the key the audience is filed under.
        /// </summary>
        string Key { get; }

        /// <summary>
        /// Determines whether the caller of the call chain belongs to the readers of a file.
        /// </summary>
        /// <param name="attachment">The file, never <see langword="null"/>.</param>
        /// <returns><see langword="true"/> when the caller may see the file.</returns>
        bool Reaches(Attachment attachment);
    }
}
