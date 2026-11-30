using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia.Migraciones;

public sealed partial class Postulaciones : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE postulaciones.postulaciones (
            id uuid CONSTRAINT pk_postulaciones PRIMARY KEY,
            postulante_id uuid NOT NULL CONSTRAINT fk_postulaciones_postulantes_postulante_id
                REFERENCES postulaciones.postulantes(id) ON DELETE RESTRICT,
            ciclo_id uuid NOT NULL CONSTRAINT fk_postulaciones_ciclos_ciclo_id
                REFERENCES postulaciones.ciclos(id) ON DELETE RESTRICT,
            programa_id uuid NOT NULL,
            beca_acumulada_id uuid,
            estado varchar(24) NOT NULL,
            numero varchar(15),
            recibida_en timestamptz,
            CONSTRAINT ck_postulaciones_recepcion CHECK ((numero IS NULL) = (recibida_en IS NULL))
        );
        CREATE UNIQUE INDEX ux_postulaciones_vigente ON postulaciones.postulaciones (postulante_id, ciclo_id)
            WHERE estado NOT IN ('Retirada', 'SinEfecto');
        CREATE UNIQUE INDEX ux_postulaciones_numero ON postulaciones.postulaciones (numero);
        CREATE INDEX ix_postulaciones_ciclo_id ON postulaciones.postulaciones (ciclo_id);
        CREATE INDEX ix_postulaciones_postulante_id ON postulaciones.postulaciones (postulante_id);

        CREATE TABLE postulaciones.postulacion_documentos (
            id uuid CONSTRAINT pk_postulacion_documentos PRIMARY KEY,
            postulacion_id uuid NOT NULL CONSTRAINT fk_postulacion_documentos_postulaciones_postulacion_id
                REFERENCES postulaciones.postulaciones(id) ON DELETE CASCADE,
            tipo text NOT NULL,
            obligatorio boolean NOT NULL
        );
        CREATE UNIQUE INDEX ix_postulacion_documentos_postulacion_id_tipo
            ON postulaciones.postulacion_documentos (postulacion_id, tipo);

        CREATE TABLE postulaciones.postulacion_versiones_documento (
            id uuid CONSTRAINT pk_postulacion_versiones_documento PRIMARY KEY,
            documento_id uuid NOT NULL CONSTRAINT fk_postulacion_versiones_documento_postulacion_documentos_docu
                REFERENCES postulaciones.postulacion_documentos(id) ON DELETE CASCADE,
            numero integer NOT NULL CHECK (numero > 0),
            referencia_archivo text NOT NULL,
            cargada_en timestamptz NOT NULL,
            vigente boolean NOT NULL
        );
        CREATE UNIQUE INDEX ix_postulacion_versiones_documento_documento_id_numero
            ON postulaciones.postulacion_versiones_documento (documento_id, numero);
        CREATE UNIQUE INDEX ux_postulacion_documento_vigente
            ON postulaciones.postulacion_versiones_documento (documento_id) WHERE vigente;

        CREATE TABLE postulaciones.postulacion_copias_perfil (
            postulacion_id uuid CONSTRAINT pk_postulacion_copias_perfil PRIMARY KEY
                CONSTRAINT fk_postulacion_copias_perfil_postulaciones_postulacion_id
                REFERENCES postulaciones.postulaciones(id) ON DELETE CASCADE,
            copia_cifrada text NOT NULL
        );
        CREATE TABLE postulaciones.postulacion_cambios_estado (
            id uuid CONSTRAINT pk_postulacion_cambios_estado PRIMARY KEY,
            postulacion_id uuid NOT NULL CONSTRAINT fk_postulacion_cambios_estado_postulaciones_postulacion_id
                REFERENCES postulaciones.postulaciones(id) ON DELETE CASCADE,
            anterior varchar(24) NOT NULL,
            nuevo varchar(24) NOT NULL,
            fecha timestamptz NOT NULL,
            actor varchar(128) NOT NULL
        );
        CREATE INDEX ix_postulacion_cambios_estado_postulacion_id
            ON postulaciones.postulacion_cambios_estado (postulacion_id);

        CREATE TABLE postulaciones.numeros_de_postulacion (
            anio integer PRIMARY KEY,
            ultimo integer NOT NULL CHECK (ultimo BETWEEN 1 AND 999999)
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var tabla in new[] { "numeros_de_postulacion", "postulacion_cambios_estado", "postulacion_copias_perfil",
            "postulacion_versiones_documento", "postulacion_documentos", "postulaciones" })
            migrationBuilder.DropTable(tabla, "postulaciones");
    }
}
