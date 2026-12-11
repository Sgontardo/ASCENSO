using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(GestionDeBecasDbContext))]
[Migration("20261212210000_OfertasYCompromisos")]
public sealed class OfertasYCompromisos : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE ofertas_de_beca (
            id uuid PRIMARY KEY,
            programa_id uuid NOT NULL,
            ciclo_id uuid NOT NULL,
            postulacion_id uuid NOT NULL,
            postulante_id uuid NOT NULL,
            universidad_id uuid NOT NULL,
            carrera_id uuid NOT NULL,
            periodo_academico_id uuid NOT NULL,
            origen text NOT NULL,
            tipo_de_cobertura text NOT NULL,
            costo_de_referencia_aplicado numeric,
            monto_por_periodo numeric NOT NULL,
            duracion_en_periodos integer NOT NULL,
            exige_compromiso boolean NOT NULL,
            fecha_limite_de_respuesta timestamptz NOT NULL,
            carta_ruta text NOT NULL,
            carta_tipo text NOT NULL,
            carta_tamano bigint NOT NULL,
            reserva_id uuid NOT NULL,
            estado text NOT NULL,
            emitida_en timestamptz NOT NULL,
            version integer NOT NULL,
            condiciones text[] NOT NULL,
            beca_id uuid,
            motivo_de_rechazo text,
            respondida_en timestamptz,
            UNIQUE (id, beca_id, programa_id)
        );
        CREATE INDEX ofertas_pendientes_por_vencimiento ON ofertas_de_beca (fecha_limite_de_respuesta)
            WHERE estado = 'Emitida';
        CREATE INDEX ofertas_por_postulante ON ofertas_de_beca (postulante_id, emitida_en);

        CREATE TABLE compromisos_del_becario (
            id uuid PRIMARY KEY,
            beca_id uuid NOT NULL,
            becario_id uuid NOT NULL,
            oferta_id uuid NOT NULL,
            programa_id uuid NOT NULL,
            coordinador_id uuid NOT NULL,
            texto_de_obligaciones text NOT NULL,
            fecha_limite_de_entrega timestamptz NOT NULL,
            estado text NOT NULL,
            requerido_en timestamptz NOT NULL,
            version integer NOT NULL,
            alerta_de_vencimiento_emitida boolean NOT NULL,
            UNIQUE (beca_id),
            FOREIGN KEY (oferta_id, beca_id, programa_id) REFERENCES ofertas_de_beca (id, beca_id, programa_id)
        );

        CREATE TABLE versiones_del_compromiso (
            id uuid PRIMARY KEY,
            compromiso_id uuid NOT NULL REFERENCES compromisos_del_becario (id),
            numero integer NOT NULL,
            archivo_ruta text NOT NULL,
            archivo_tipo text NOT NULL,
            archivo_tamano bigint NOT NULL,
            cargada_en timestamptz NOT NULL,
            resultado text,
            motivo_de_rechazo text,
            revisada_por uuid,
            revisada_en timestamptz,
            UNIQUE (compromiso_id, numero)
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        DROP TABLE versiones_del_compromiso;
        DROP TABLE compromisos_del_becario;
        DROP TABLE ofertas_de_beca;
        """);
}
