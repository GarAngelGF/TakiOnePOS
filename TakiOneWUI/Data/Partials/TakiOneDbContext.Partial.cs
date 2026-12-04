using Microsoft.EntityFrameworkCore;
using TakiOneWUI.Data.Generated.Entities;

namespace TakiOneWUI.Data.Generated.Context;

// Código manual protegido contra sobreescritura al regenerar Data/Generated/.
public partial class TakiOneDbContext
{
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        // Regla 4.4: Declaración explícita de triggers AFTER INSERT, UPDATE en SQL Server
        // para evitar errores con la cláusula OUTPUT de Entity Framework Core.
        modelBuilder.Entity<Departamentos>(entity =>
        {
            entity.ToTable("Departamentos", "inv", tb =>
                tb.HasTrigger("TR_Departamentos_MaxUnNivelSubdepartamento"));
        });

        modelBuilder.Entity<MovimientosCaja>(entity =>
        {
            entity.ToTable("MovimientosCaja", "pos", tb =>
                tb.HasTrigger("TR_MovimientosCaja_ValidarSigno"));
        });

        modelBuilder.Entity<AbonosPedidoCliente>(entity =>
        {
            entity.ToTable("AbonosPedidoCliente", "pos", tb =>
                tb.HasTrigger("TR_AbonosPedidoCliente_ValidarLimite"));
        });
    }
}
