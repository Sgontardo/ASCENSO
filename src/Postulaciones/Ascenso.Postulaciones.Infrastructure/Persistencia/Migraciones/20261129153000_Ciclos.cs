using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(PostulacionesDbContext))]
[Migration("20261129153000_Ciclos")]
public sealed class Ciclos : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE EXTENSION IF NOT EXISTS btree_gist;

            CREATE TABLE postulaciones.ciclos (
                id uuid CONSTRAINT pk_ciclos PRIMARY KEY,
                programa_id uuid NOT NULL,
                periodo_academico_id uuid NOT NULL,
                periodo_academico varchar(32) NOT NULL,
                apertura timestamptz NOT NULL,
                cierre timestamptz NOT NULL,
                limite_subsanacion timestamptz NOT NULL,
                cupo integer NOT NULL,
                promedio_minimo numeric,
                umbral_ingreso numeric,
                estado integer NOT NULL,
                documentos jsonb NOT NULL,
                elegibilidad jsonb NOT NULL,
                CONSTRAINT ck_ciclos_fechas CHECK (apertura < cierre AND cierre < limite_subsanacion),
                CONSTRAINT ck_ciclos_cupo CHECK (cupo > 0),
                CONSTRAINT ex_ciclos_ventana_de_programa EXCLUDE USING gist
                    (programa_id WITH =, tstzrange(apertura, cierre, '[)') WITH &&)
            );

            CREATE INDEX ix_ciclos_estado_apertura ON postulaciones.ciclos (estado, apertura);
            CREATE INDEX ix_ciclos_estado_cierre ON postulaciones.ciclos (estado, cierre);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("ciclos", "postulaciones");
}
