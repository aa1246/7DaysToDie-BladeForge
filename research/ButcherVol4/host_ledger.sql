-- Host-only SQLite reference. Keep the save UUID and HMAC secret with the world, never in client configs.
PRAGMA journal_mode=WAL;
PRAGMA synchronous=FULL;
PRAGMA foreign_keys=ON;

CREATE TABLE IF NOT EXISTS corpse_identity(
    save_id TEXT NOT NULL,
    corpse_id TEXT NOT NULL,
    CHECK(length(save_id)=32 AND length(corpse_id)=32),
    PRIMARY KEY(save_id, corpse_id)
) WITHOUT ROWID;

-- "native_source" must identify an instance across save/restart, not merely entity ID or position.
CREATE TABLE IF NOT EXISTS corpse_alias(
    save_id TEXT NOT NULL,
    native_source TEXT NOT NULL,
    corpse_id TEXT NOT NULL,
    PRIMARY KEY(save_id, native_source),
    FOREIGN KEY(save_id, corpse_id) REFERENCES corpse_identity(save_id, corpse_id)
) WITHOUT ROWID;

CREATE TABLE IF NOT EXISTS corpse_claim(
    save_id TEXT NOT NULL,
    corpse_id TEXT NOT NULL,
    recipient TEXT NOT NULL CHECK(length(recipient) BETWEEN 1 AND 128),
    origin INTEGER NOT NULL CHECK(origin IN (1,2)),
    meat INTEGER NOT NULL CHECK(meat BETWEEN 1 AND 10),
    fat INTEGER NOT NULL CHECK(fat BETWEEN 1 AND 10),
    leather INTEGER NOT NULL CHECK(leather BETWEEN 1 AND 10),
    granted INTEGER NOT NULL DEFAULT 0 CHECK(granted IN (0,1)),
    PRIMARY KEY(save_id, corpse_id),
    FOREIGN KEY(save_id, corpse_id) REFERENCES corpse_identity(save_id, corpse_id)
) WITHOUT ROWID;

CREATE TRIGGER IF NOT EXISTS corpse_claim_immutable
BEFORE UPDATE ON corpse_claim
WHEN OLD.save_id<>NEW.save_id OR OLD.corpse_id<>NEW.corpse_id OR OLD.recipient<>NEW.recipient
OR OLD.origin<>NEW.origin OR OLD.meat<>NEW.meat OR OLD.fat<>NEW.fat OR OLD.leather<>NEW.leather OR NEW.granted<OLD.granted
BEGIN SELECT RAISE(ABORT,'immutable claim'); END;

CREATE TRIGGER IF NOT EXISTS corpse_alias_immutable
BEFORE UPDATE ON corpse_alias
WHEN OLD.save_id<>NEW.save_id OR OLD.native_source<>NEW.native_source OR OLD.corpse_id<>NEW.corpse_id
BEGIN SELECT RAISE(ABORT,'immutable corpse alias'); END;

-- Stage: INSERT INTO corpse_claim(...) VALUES(...) ON CONFLICT(save_id,corpse_id) DO NOTHING;
-- Delivery acknowledgement: UPDATE corpse_claim SET granted=1 WHERE save_id=? AND corpse_id=? AND granted=0;
-- The sink is a separate contract: receipt uniqueness and all item credits in ONE native durable transaction.
-- Until atomic recipient storage is verified in the actual engine, do not deliver, drop or issue raw grants.
