ALTER TABLE agents ADD COLUMN metrics jsonb NULL;
ALTER TABLE check_results ADD COLUMN metric jsonb NULL;
