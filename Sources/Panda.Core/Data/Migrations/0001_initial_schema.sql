CREATE TABLE members (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL CHECK (length(trim(name)) > 0),
    color TEXT NOT NULL,
    position INTEGER NOT NULL,
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL,
    deleted_at TEXT
) STRICT;

CREATE TABLE categories (
    id TEXT PRIMARY KEY,
    name TEXT CHECK (name IS NULL OR length(trim(name)) > 0),
    icon TEXT NOT NULL,
    color TEXT NOT NULL,
    color_light TEXT NOT NULL,
    position INTEGER NOT NULL,
    is_optional INTEGER NOT NULL DEFAULT 0 CHECK (is_optional IN (0, 1)),
    is_hidden INTEGER NOT NULL DEFAULT 0 CHECK (is_hidden IN (0, 1)),
    is_custom INTEGER NOT NULL DEFAULT 0 CHECK (is_custom IN (0, 1)),
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL,
    CHECK (is_custom = 0 OR name IS NOT NULL)
) STRICT;

CREATE TABLE chores (
    id TEXT PRIMARY KEY,
    category_id TEXT NOT NULL REFERENCES categories (id),
    name TEXT CHECK (name IS NULL OR length(trim(name)) > 0),
    points INTEGER NOT NULL CHECK (points BETWEEN 1 AND 10),
    position INTEGER NOT NULL,
    is_hidden INTEGER NOT NULL DEFAULT 0 CHECK (is_hidden IN (0, 1)),
    is_custom INTEGER NOT NULL DEFAULT 0 CHECK (is_custom IN (0, 1)),
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL,
    CHECK (is_custom = 0 OR name IS NOT NULL)
) STRICT;

CREATE INDEX ix_chores_category_id_position ON chores (category_id, position);

CREATE TABLE ticks (
    id TEXT PRIMARY KEY,
    member_id TEXT NOT NULL REFERENCES members (id),
    chore_id TEXT NOT NULL REFERENCES chores (id),
    points INTEGER NOT NULL CHECK (points BETWEEN 1 AND 10),
    done_on TEXT NOT NULL CHECK (done_on GLOB '[0-9][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]'),
    done_at TEXT NOT NULL,
    comment TEXT CHECK (comment IS NULL OR length(trim(comment)) > 0),
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL,
    deleted_at TEXT
) STRICT;

CREATE INDEX ix_ticks_done_on ON ticks (done_on);
CREATE INDEX ix_ticks_member_id_done_on ON ticks (member_id, done_on);
