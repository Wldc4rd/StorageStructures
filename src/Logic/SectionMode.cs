// Section units: the one gate the presenter and the tests ask. With the switch OFF the plan is the bay planner's plan exactly
// (UnitPlanner.Plan: one unit type per full-height bay), field for field; ON, the section planner's (SectionPacker, later files),
// which divides every run into 1 m x 1 m sections and packs modular units of whole sections. Pure, no Unity.
namespace StorageStructures.Logic
{
    public static class SectionMode
    {
        // Whether section mode is in force: the switch, and the cabinets switch it needs (its units are the cabinet families').
        public static bool On(bool sectionUnits, bool cabinets) => sectionUnits && cabinets;

        // What the building's bays show at the start of a pass, for the comparison that says which to draw. The bay plan is made in both modes (it places the
        // trophies, rafters and hooks) and remembered as shown, but in section mode no bay is drawn: after a flip NOTHING of it is shown, whatever was
        // remembered. (Compared with the remembered plan no bay had changed, so with the switch turned off the room stayed bare.)
        public static T ShownBefore<T>(bool sections, bool was, T remembered) where T : class => sections == was ? remembered : null;
    }
}
