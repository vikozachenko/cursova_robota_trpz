-- Демо-паролі для навчального прототипу.
-- Запускається ВРУЧНУ користувачем; застосунок сам нічого в БД не змінює.
-- Усім демо-акаунтам (@demo.mobility.test) буде встановлено пароль: Demo12345!
-- Збережено bcrypt-хеш (cost 12), пароль у відкритому вигляді в БД не зберігається.
-- Перед запуском зробіть резервну копію таблиці USER.

UPDATE `USER`
SET password_hash = '$2y$12$aIdyqaZguJvSTSEjIuew9edV517elKoexXvF0lS/bg0oVFkHCrAuG'
WHERE email LIKE '%@demo.mobility.test';

SELECT user_id, email, account_status FROM `USER` WHERE email LIKE '%@demo.mobility.test' ORDER BY user_id;
