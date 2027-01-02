using KleeneStar.Core.WebControl;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// What a write of an object is judged by beyond the caller's permission. The form endpoint
    /// and every writer without a form ask here, so a rule holds whichever way an object is
    /// written.
    /// </summary>
    public static class ObjectWriteRules
    {
        /// <summary>
        /// Determines whether an object may be created below another one: the home page of a
        /// workspace is not part of the page tree. It is read unrestricted, so the rule also
        /// holds for a home page the caller cannot read.
        /// </summary>
        /// <param name="parentId">The parent.</param>
        /// <returns><see langword="true"/> when it may be a parent.</returns>
        public static bool MayBeParent(Guid parentId)
        {
            return !CoreHub.WorkspaceManager.IsHome(ObjectHierarchy.Read(parentId));
        }

        /// <summary>
        /// Determines whether an identity may put a security level on an object: the level
        /// belongs to the class of the object and the identity is cleared for it. An unchanged
        /// level is no new decision, and clearing one is always allowed.
        /// </summary>
        /// <param name="classId">The class of the object.</param>
        /// <param name="current">The level the object has.</param>
        /// <param name="securityLevelId">The level it is to have.</param>
        /// <param name="identityId">The identity.</param>
        /// <returns><see langword="true"/> when the level may be set.</returns>
        public static bool MayAssignSecurityLevel(Guid classId, Guid? current, Guid securityLevelId, Guid identityId)
        {
            return securityLevelId == Guid.Empty
                || current == securityLevelId
                || (classId != Guid.Empty
                    && CoreHub.SecurityLevelManager.GetAssignableSecurityLevels(classId, identityId).Any(x => x.Id == securityLevelId));
        }

        /// <summary>
        /// Determines whether another object already has a value in a field that is unique. A
        /// field that is not, a workflow state and an empty value are never taken.
        /// </summary>
        /// <remarks>
        /// Numbers and dates are compared by what they say: <c>5</c> and <c>5.0</c> are the same
        /// number, a day with and without a time of midnight the same day. An account is stored
        /// by its name where a person chose it and by its id where an import did, so it is looked
        /// for in every form (<see cref="AccountSpellings"/>). Everything else is compared as the
        /// text it is stored as. Who writes the value afterwards asks while holding
        /// <see cref="HoldUnique(Guid)"/>.
        /// </remarks>
        /// <param name="field">The field.</param>
        /// <param name="data">The value in its storage form.</param>
        /// <param name="exceptObjectId">The object that may have it, or <see cref="Guid.Empty"/>
        /// for one that does not exist yet.</param>
        /// <returns><see langword="true"/> when the value is taken.</returns>
        public static bool IsTaken(Field field, string data, Guid exceptObjectId)
        {
            if (field is not { Unique: true, FieldType: not FieldType.Workflow } || string.IsNullOrWhiteSpace(data))
            {
                return false;
            }

            if (field.FieldType == FieldType.User)
            {
                return ModelHub.IsValueTaken(field.Id, AccountSpellings(data), exceptObjectId);
            }

            if (TryReadNumber(field.FieldType, data, out var number))
            {
                // the digits every spelling shares; one with an exponent may share none
                var digits = Write(Math.Abs(number));

                return ModelHub.GetValueData(field.Id, digits.StartsWith("0.", StringComparison.Ordinal) ? digits[2..] : digits, true, exceptObjectId)
                    .Any(x => TryReadNumber(field.FieldType, x, out var other) && other == number);
            }

            if (TryReadDate(field.FieldType, data, out var date))
            {
                return ModelHub.GetValueData(field.Id, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), false, exceptObjectId)
                    .Any(x => TryReadDate(field.FieldType, x, out var other) && other == date);
            }

            return ModelHub.IsValueTaken(field.Id, [data], exceptObjectId);
        }

        /// <summary>
        /// Refuses a value another object already has in a field that is unique. The value the
        /// object carries already is no new decision and passes.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <param name="data">The value in its storage form.</param>
        /// <param name="exceptObjectId">The object that may have it.</param>
        /// <exception cref="UniqueValueException">The value is taken.</exception>
        public static void DemandFree(Field field, string data, Guid exceptObjectId)
        {
            if (IsTaken(field, data, exceptObjectId)
                && !string.Equals(CoreHub.ValueManager.GetValue(exceptObjectId, field.Id)?.Data, data, StringComparison.Ordinal))
            {
                throw new UniqueValueException(field.DisplayName ?? field.Name);
            }
        }

        /// <summary>
        /// Keeps the unique values of a class still: what <see cref="IsTaken"/> answers while the
        /// handle is held is still so when the commit is written. Two objects saved at once would
        /// otherwise both find a value free.
        /// </summary>
        /// <remarks>
        /// It is taken before anything is written and released after the commit. Whoever needs the
        /// <see cref="HierarchyLock"/> as well takes this one first.
        /// </remarks>
        /// <param name="classId">The class of the object about to be written.</param>
        /// <returns>The handle, or <see langword="null"/> when the class has no unique field.</returns>
        public static IDisposable HoldUnique(Guid classId)
        {
            return HoldUnique(ClassFields.All(classId));
        }

        /// <summary>
        /// Keeps the values of the unique ones among some fields still, like
        /// <see cref="HoldUnique(Guid)"/>.
        /// </summary>
        /// <param name="fields">The fields about to be written.</param>
        /// <returns>The handle, or <see langword="null"/> when none of them is unique.</returns>
        public static IDisposable HoldUnique(IEnumerable<Field> fields)
        {
            return fields.Any(x => x is { Unique: true, FieldType: not FieldType.Workflow }) ? UniqueValueLock.Enter() : null;
        }

        /// <summary>
        /// Returns one form for all values <see cref="IsTaken"/> takes for the same, so the
        /// values of a set can be compared with each other.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <param name="data">The value in its storage form.</param>
        /// <returns>The form.</returns>
        internal static string Canonical(Field field, string data)
        {
            return field.FieldType == FieldType.User ? AccountSpellings(data) is [_, var ids, ..] ? ids : data
                : TryReadNumber(field.FieldType, data, out var number) ? Write(number)
                : TryReadDate(field.FieldType, data, out var date) ? date.Ticks.ToString(CultureInfo.InvariantCulture)
                : data;
        }

        /// <summary>
        /// Reads the value of a field that stores a number.
        /// </summary>
        /// <param name="type">The type of the field.</param>
        /// <param name="data">The stored value.</param>
        /// <param name="number">The number.</param>
        /// <returns><see langword="true"/> when the field stores numbers and the value is one.</returns>
        private static bool TryReadNumber(FieldType type, string data, out decimal number)
        {
            number = default;

            return type is FieldType.Number or FieldType.Rating or FieldType.Slider or FieldType.Estimate
                && decimal.TryParse(data, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
        }

        /// <summary>
        /// Reads the value of a field that stores a date.
        /// </summary>
        /// <param name="type">The type of the field.</param>
        /// <param name="data">The stored value.</param>
        /// <param name="date">The date.</param>
        /// <returns><see langword="true"/> when the field stores dates and the value is one.</returns>
        private static bool TryReadDate(FieldType type, string data, out DateTime date)
        {
            date = default;

            return type == FieldType.Date && DateTime.TryParse(data, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out date);
        }

        /// <summary>
        /// Writes a number without the zeros that say nothing.
        /// </summary>
        /// <param name="number">The number.</param>
        /// <returns>The text.</returns>
        private static string Write(decimal number)
        {
            return number.ToString("0.############################", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Returns the forms the value of an account field may be stored in: as it is given, and
        /// by the ids, names, user names and e-mail addresses of the accounts it names. A name
        /// several active accounts share stands for none of them, so it is compared as text only.
        /// </summary>
        /// <param name="data">The value; several accounts are separated by semicolons.</param>
        /// <returns>The forms.</returns>
        private static List<string> AccountSpellings(string data)
        {
            var spellings = new List<string> { data };
            var known = CoreHub.IdentityManager.GetIdentities(new Query<Identity>()).ToList();

            bool Same(string left, string right) => !string.IsNullOrWhiteSpace(left) && string.Equals(left.Trim(), right?.Trim(), StringComparison.OrdinalIgnoreCase);

            Identity Named(string name)
            {
                var found = known.Where(x => x.State == IdentityState.Active && Same(x.Name, name)).Take(2).ToList();

                return found.Count == 1 ? found[0] : null;
            }

            var accounts = data
                .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(text => Guid.TryParse(text, out var id)
                    ? known.FirstOrDefault(x => x.Id == id)
                    : known.FirstOrDefault(x => Same(x.UserName, text)) ?? known.FirstOrDefault(x => Same(x.Email, text)) ?? Named(text))
                .ToList();

            if (accounts.Count == 0 || accounts.Contains(null))
            {
                return spellings;
            }

            foreach (var form in new Func<Identity, string>[]
            {
                x => x.Id.ToString(),
                x => Named(x.Name)?.Id == x.Id ? x.Name : null,
                x => x.UserName,
                x => x.Email
            })
            {
                var parts = accounts.Select(form).ToList();

                if (!parts.Any(string.IsNullOrWhiteSpace))
                {
                    spellings.Add(string.Join(';', parts));
                }
            }

            return spellings;
        }

        /// <summary>
        /// Determines whether a value of a cascading reference is a complete path through the
        /// levels of its field. A path the object already has stays valid.
        /// </summary>
        /// <param name="db">The context the path is looked up in.</param>
        /// <param name="field">The field.</param>
        /// <param name="value">The submitted value.</param>
        /// <param name="previous">The stored value, or <see langword="null"/>.</param>
        /// <returns><see langword="true"/> when the value may be stored.</returns>
        internal static bool IsReferencePath(KleeneStarDbContext db, Field field, string value, string previous)
        {
            var path = CascadingReference.ReadPath(value);

            if (path is { Length: 0 } && !field.Required)
            {
                return true;
            }

            if (path is { Length: > 0 } && previous is not null && path.SequenceEqual(CascadingReference.ReadPath(previous) ?? []))
            {
                return true;
            }

            var levels = CascadingReference.Read(field.ReferenceLevels);

            return path is { Length: > 0 } && path.Length == levels.Count && CascadingReference.Matches(db, levels, path);
        }
    }
}
