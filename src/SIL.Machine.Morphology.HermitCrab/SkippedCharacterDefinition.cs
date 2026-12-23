using System.Collections.Generic;
using SIL.Machine.FeatureModel;
using SIL.ObjectModel;

namespace SIL.Machine.Morphology.HermitCrab
{
    /// <summary>
    /// A segment or boundary definition that a <see cref="CharacterDefinitionTable"/> did not add because one of
    /// its representations was already defined.
    /// </summary>
    public class SkippedCharacterDefinition
    {
        internal SkippedCharacterDefinition(
            IList<string> representations,
            FeatureSymbol type,
            CharacterDefinition existing
        )
        {
            Representations = new ReadOnlyCollection<string>(representations);
            Type = type;
            Existing = existing;
        }

        /// <summary>The representations the skipped definition offered, as given.</summary>
        public ReadOnlyCollection<string> Representations { get; }

        /// <summary>Segment or boundary, matching <see cref="CharacterDefinition.Type"/>.</summary>
        public FeatureSymbol Type { get; }

        /// <summary>The earlier definition that holds the first colliding representation and was kept.</summary>
        public CharacterDefinition Existing { get; }
    }
}
