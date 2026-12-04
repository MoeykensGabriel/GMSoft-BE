using GMSoft.Domain.Common;

namespace GMSoft.Domain.Entities;

/// <summary>
/// Una carga de combustible de un camión. Es el primer gasto que controla la oficina.
///
/// El sistema no sabe cuánto quedaba en el tanque. El consumo se mide "de tanque lleno a
/// tanque lleno": entre dos cargas con <see cref="IsFullTank"/>, todo lo cargado después
/// de la primera es lo que el camión gastó en esos km. Sin tanques llenos, solo queda el
/// promedio por período, con un error de hasta una capacidad de tanque.
/// </summary>
public class VehicleFuelLoad : BaseEntity
{
    public Guid VehicleId { get; set; }
    public Vehicle Vehicle { get; set; } = null!;

    /// <summary>El día de la carga, en hora de Argentina.</summary>
    public DateOnly FueledOn { get; set; }

    /// <summary>Litros cargados. Siempre positivo.</summary>
    public decimal Liters { get; set; }

    /// <summary>Lo que se pagó. Null si no se informó.</summary>
    public decimal? TotalCost { get; set; }

    /// <summary>Km del tablero al cargar. Null si no se informó.</summary>
    public int? Kilometers { get; set; }

    /// <summary>
    /// Lo declara quien cargó: se llenó hasta que cortó el surtidor. El sistema no puede
    /// comprobarlo; un dato falso se ve como un consumo raro en el tramo siguiente.
    /// </summary>
    public bool IsFullTank { get; set; }

    /// <summary>Estación, número de ticket o factura.</summary>
    public string? Notes { get; set; }

    public Guid? RegisteredByUserId { get; set; }
}
