-- Somente contagens. Cada linha compara o estado mais recente de duas origens no mesmo espaço.
BEGIN READ ONLY;
WITH pairs AS (
    SELECT row_number() OVER (ORDER BY a."SourceId", b."SourceId") AS pair,
           a."SourceId" AS a, b."SourceId" AS b
    FROM "PluggyConnections" a JOIN "PluggyConnections" b
      ON a."WorkspaceId" = b."WorkspaceId" AND a."ConnectorId" = b."ConnectorId"
     AND a."SourceId" < b."SourceId"
), latest AS (
    SELECT DISTINCT ON (b."SourceId", j->>'ExternalAccountRef', j->>'ExternalMovementRef')
           b."SourceId" AS source, CASE WHEN i."Status" IN ('AlreadyImported', 'Imported') THEN 'Applied' ELSE i."Status" END AS status, j AS payload
    FROM "ImportBatches" b JOIN "ImportBatchItems" i
      ON i."WorkspaceId" = b."WorkspaceId" AND i."BatchId" = b."Id"
    CROSS JOIN LATERAL (SELECT i."Payload"::jsonb AS j) x
    ORDER BY b."SourceId", j->>'ExternalAccountRef', j->>'ExternalMovementRef',
             b."ObservationOrder" DESC, i."Number" DESC
), counts AS (
    SELECT p.pair, coalesce(l.status, 'Todos') AS status, k.method, k.signature,
           count(*) FILTER (WHERE source = a) AS a, count(*) FILTER (WHERE source = b) AS b
    FROM pairs p JOIN latest l ON l.source IN (p.a, p.b)
    CROSS JOIN LATERAL (VALUES
      ('referencias_exatas', jsonb_build_array(payload->'ExternalAccountRef', payload->'ExternalMovementRef')),
      ('campos_para_revisao', jsonb_build_array(payload->'Description', payload->'MovementDate',
          payload->'Amount', payload->'Currency', payload->'Direction'))
    ) k(method, signature)
    GROUP BY GROUPING SETS ((p.pair, l.status, k.method, k.signature), (p.pair, k.method, k.signature))
)
SELECT pair, method, status, sum(least(a,b)) AS comuns,
       sum(greatest(a-b,0)) AS exclusivos_a, sum(greatest(b-a,0)) AS exclusivos_b
FROM counts GROUP BY pair, method, status ORDER BY pair, method, status;
ROLLBACK;
