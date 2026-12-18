namespace MercuryLaser.Machine;

/// <summary>
/// Which way engraving works across the table. The laser's air blows from the front to the
/// back, so smoke from the row being burned drifts toward the back of the table.
/// </summary>
public enum EngraveOrder
{
    /// <summary>
    /// Start at the back and work toward the front, as the old driver does. Smoke drifts
    /// back over what is already engraved.
    /// </summary>
    BackToFront,

    /// <summary>
    /// Start at the front and work toward the back, so smoke drifts over wood that is still
    /// to be engraved. Each row steps back toward the home corner. Not yet run on the laser.
    /// </summary>
    FrontToBack,
}
