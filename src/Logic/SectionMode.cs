// Section units: the one gate the presenter and the tests ask. With the switch OFF the plan is the bay planner's plan exactly
// (UnitPlanner.Plan: one unit type per full-height bay), field for field; ON, the section planner's (SectionPacker, later files),
// which divides every run into 1 m x 1 m sections and packs modular units of whole sections. Pure, no Unity.
namespace StorageStructures.Logic
{
    public static class SectionMode
    {
        // Whether section mode is in force: the switch, and the cabinets switch it needs (its units are the cabinet families').
        public static bool On(bool sectionUnits, bool cabinets) => sectionUnits && cabinets;
    }
}
