CREATE TABLE sync_state (
    id INTEGER PRIMARY KEY CHECK (id = 1),
    household_id TEXT,
    household_key BLOB,
    device_id TEXT NOT NULL,
    cursor INTEGER NOT NULL DEFAULT 0,
    is_tracking INTEGER NOT NULL DEFAULT 0 CHECK (is_tracking IN (0, 1)),
    last_synced_at TEXT,
    CHECK ((household_id IS NULL) = (household_key IS NULL))
) STRICT;

INSERT INTO sync_state (id, device_id) VALUES (1, lower(hex(randomblob(16))));

CREATE TABLE sync_outbox (
    seq INTEGER PRIMARY KEY AUTOINCREMENT,
    entity TEXT NOT NULL,
    row_id TEXT NOT NULL
) STRICT;
CREATE TRIGGER trg_members_sync_insert AFTER INSERT ON members
WHEN (SELECT is_tracking FROM sync_state WHERE id = 1) = 1
BEGIN
    INSERT INTO sync_outbox (entity, row_id) VALUES ('member', NEW.id);
END;
CREATE TRIGGER trg_members_sync_update AFTER UPDATE ON members
WHEN (SELECT is_tracking FROM sync_state WHERE id = 1) = 1
BEGIN
    INSERT INTO sync_outbox (entity, row_id) VALUES ('member', NEW.id);
END;
CREATE TRIGGER trg_categories_sync_insert AFTER INSERT ON categories
WHEN (SELECT is_tracking FROM sync_state WHERE id = 1) = 1
BEGIN
    INSERT INTO sync_outbox (entity, row_id) VALUES ('category', NEW.id);
END;
CREATE TRIGGER trg_categories_sync_update AFTER UPDATE ON categories
WHEN (SELECT is_tracking FROM sync_state WHERE id = 1) = 1
BEGIN
    INSERT INTO sync_outbox (entity, row_id) VALUES ('category', NEW.id);
END;
CREATE TRIGGER trg_chores_sync_insert AFTER INSERT ON chores
WHEN (SELECT is_tracking FROM sync_state WHERE id = 1) = 1
BEGIN
    INSERT INTO sync_outbox (entity, row_id) VALUES ('chore', NEW.id);
END;
CREATE TRIGGER trg_chores_sync_update AFTER UPDATE ON chores
WHEN (SELECT is_tracking FROM sync_state WHERE id = 1) = 1
BEGIN
    INSERT INTO sync_outbox (entity, row_id) VALUES ('chore', NEW.id);
END;
CREATE TRIGGER trg_ticks_sync_insert AFTER INSERT ON ticks
WHEN (SELECT is_tracking FROM sync_state WHERE id = 1) = 1
BEGIN
    INSERT INTO sync_outbox (entity, row_id) VALUES ('tick', NEW.id);
END;
CREATE TRIGGER trg_ticks_sync_update AFTER UPDATE ON ticks
WHEN (SELECT is_tracking FROM sync_state WHERE id = 1) = 1
BEGIN
    INSERT INTO sync_outbox (entity, row_id) VALUES ('tick', NEW.id);
END;
