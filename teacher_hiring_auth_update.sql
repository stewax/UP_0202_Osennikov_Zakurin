USE teacher_hiring;

ALTER TABLE users
    ADD COLUMN login VARCHAR(100) NULL AFTER user_id,
    ADD COLUMN must_change_password BOOLEAN NOT NULL DEFAULT FALSE;

UPDATE users SET login = email WHERE login IS NULL;

ALTER TABLE users
    MODIFY login VARCHAR(100) NOT NULL,
    ADD CONSTRAINT uq_users_login UNIQUE (login);

INSERT INTO roles (role_name)
SELECT 'Сотрудник'
WHERE NOT EXISTS (
    SELECT 1 FROM roles WHERE role_name = 'Сотрудник'
);
