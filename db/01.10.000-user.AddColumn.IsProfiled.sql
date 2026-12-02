ALTER TABLE IF EXISTS public."user"
    ADD COLUMN is_profiled boolean NOT NULL DEFAULT false;

UPDATE version_info
SET
  version = '01.10.000',
  released_at = '2026-12-02 00:00:00.00000+00',
  deployed_at = now(),
  description = 'user.AddColumn.IsProfiled'
WHERE key = 'DataGEMS.Gateway.db'
