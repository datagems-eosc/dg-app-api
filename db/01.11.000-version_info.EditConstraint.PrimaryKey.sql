BEGIN;
DO $$
DECLARE
    previous_version CONSTANT varchar := '01.10.000';
    this_version CONSTANT varchar := '01.11.000';
    current_version varchar;
BEGIN
    IF EXISTS (SELECT 1 FROM public.version_info WHERE key = 'DataGEMS.Gateway.db' AND version = this_version) THEN
        RAISE NOTICE 'Version % is already applied, nothing to do', this_version;
        RETURN;
    END IF;
    SELECT max(version) INTO current_version FROM public.version_info WHERE key = 'DataGEMS.Gateway.db';
    IF current_version IS DISTINCT FROM previous_version THEN
        RAISE EXCEPTION 'Version % expects version %, but the database is at %', this_version, previous_version, current_version;
    END IF;

    ALTER TABLE public.version_info
        DROP CONSTRAINT version_info_pkey,
        ADD CONSTRAINT version_info_pkey PRIMARY KEY (key, version);

    INSERT INTO public.version_info (key, version, released_at, deployed_at, description)
    VALUES ('DataGEMS.Gateway.db', this_version, '2026-12-28 00:00:00.00000+00', now(), 'version_info.EditConstraint.PrimaryKey');
END $$;
COMMIT;
