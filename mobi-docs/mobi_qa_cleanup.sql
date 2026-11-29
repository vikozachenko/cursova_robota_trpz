-- MOBI: видалення тестових даних із бази micromobility_sharing_v2
-- Запускати ПОВНІСТЮ в одному вікні MySQL Workbench. Застосунок перед цим зупинити.
-- За замовчуванням скрипт НІЧОГО НЕ ЗМІНЮЄ: наприкінці стоїть ROLLBACK (пробний прогін).
-- Перегляньте результати. Якщо все правильно, замініть ROLLBACK на COMMIT і запустіть ще раз.
-- Якщо виконання зупинилося з помилкою, виконайте окремо: ROLLBACK;
--
-- ОЧІКУВАНІ КІЛЬКОСТІ (пораховані 29.11 за списками в застосунку, @include_tetiana = 0):
--   PAYMENT 17, TRIP 36, BOOKING 54, MAINTENANCE (test vehicles) 31, (test users) 0,
--   VEHICLE 21, USER 13, TARIFF 13, ZONE 11, VEHICLE_TYPE 2; AUDIT_LOG - не порахована.
--   Залишиться: users 19, vehicles 24, tariffs 3, zones 5, types 3.
--   При @include_tetiana = 1: TRIP 37, BOOKING 56, USER 14 (платежі її поїздки не порахував).
--   Якщо ваші цифри інші - НЕ ставте COMMIT, спершу з'ясуйте причину.
--
-- Журнал аудиту: видаляються лише записи тестових користувачів (@audit_from = NULL).
-- Оновлені очікувані кількості на 29.11 (після раунду 4): PAYMENT 21, TRIP 40, BOOKING 64, MAINTENANCE 35,
--   VEHICLE 22, USER 29, TARIFF 15, ZONE 13, VEHICLE_TYPE 2. Залишиться: users 19, vehicles 24, tariffs 3, zones 5, types 3.

SET NAMES utf8mb4;
USE `micromobility_sharing_v2`;

SET @include_tetiana := 0;              -- 1 = видалити також tetiana.test@demo.mobility.test
SET @audit_from := NULL;                 -- NULL = лише записи тестових користувачів (рішення власниці 29.11); дата = увесь журнал від неї
SET @old_safe := @@SQL_SAFE_UPDATES;
SET SQL_SAFE_UPDATES = 0;

DROP TEMPORARY TABLE IF EXISTS t_user;
DROP TEMPORARY TABLE IF EXISTS t_vehicle;
DROP TEMPORARY TABLE IF EXISTS t_booking;
DROP TEMPORARY TABLE IF EXISTS t_trip;

CREATE TEMPORARY TABLE t_user (PRIMARY KEY (user_id)) AS
SELECT user_id FROM `USER`
WHERE email LIKE '%@test.local'
   OR email IN ('a@b', 'a@b.co')
   OR email LIKE 'qa3-%@demo.mobility.test'
   OR (@include_tetiana = 1 AND email = 'tetiana.test@demo.mobility.test');

CREATE TEMPORARY TABLE t_vehicle (PRIMARY KEY (vehicle_id)) AS
SELECT vehicle_id FROM `VEHICLE`
WHERE registration_number LIKE 'QA-TEST%'
   OR registration_number LIKE 'QA3-%';

CREATE TEMPORARY TABLE t_booking (PRIMARY KEY (booking_id)) AS
SELECT b.booking_id
FROM `BOOKING` b
LEFT JOIN t_user u ON u.user_id = b.user_id
LEFT JOIN t_vehicle v ON v.vehicle_id = b.vehicle_id
WHERE u.user_id IS NOT NULL OR v.vehicle_id IS NOT NULL;

CREATE TEMPORARY TABLE t_trip (PRIMARY KEY (trip_id)) AS
SELECT t.trip_id FROM `TRIP` t JOIN t_booking b ON b.booking_id = t.booking_id;

-- ===== ПЕРЕГЛЯД: що буде видалено =====
SELECT u.user_id, u.first_name, u.last_name, u.email
FROM `USER` u JOIN t_user x ON x.user_id = u.user_id ORDER BY u.user_id;

SELECT v.vehicle_id, v.registration_number
FROM `VEHICLE` v JOIN t_vehicle x ON x.vehicle_id = v.vehicle_id ORDER BY v.vehicle_id;

-- Увага: тут мають бути лише ті «справжні» користувачі, чиї бронювання тестового транспорту вам не потрібні
SELECT b.booking_id, u.email AS non_test_user, v.registration_number AS test_vehicle
FROM `BOOKING` b
JOIN t_vehicle tv ON tv.vehicle_id = b.vehicle_id
JOIN `VEHICLE` v ON v.vehicle_id = b.vehicle_id
JOIN `USER` u ON u.user_id = b.user_id
LEFT JOIN t_user tu ON tu.user_id = b.user_id
WHERE tu.user_id IS NULL;

START TRANSACTION;

DELETE FROM `PAYMENT` WHERE trip_id IN (SELECT trip_id FROM t_trip);
SELECT 'PAYMENT' AS deleted_from, ROW_COUNT() AS row_count;
DELETE FROM `TRIP` WHERE trip_id IN (SELECT trip_id FROM t_trip);
SELECT 'TRIP' AS deleted_from, ROW_COUNT() AS row_count;
DELETE FROM `BOOKING` WHERE booking_id IN (SELECT booking_id FROM t_booking);
SELECT 'BOOKING' AS deleted_from, ROW_COUNT() AS row_count;

DELETE FROM `MAINTENANCE` WHERE vehicle_id IN (SELECT vehicle_id FROM t_vehicle);
SELECT 'MAINTENANCE (test vehicles)' AS deleted_from, ROW_COUNT() AS row_count;
DELETE FROM `MAINTENANCE` WHERE user_id IN (SELECT user_id FROM t_user);
SELECT 'MAINTENANCE (test users)' AS deleted_from, ROW_COUNT() AS row_count;

DELETE FROM `AUDIT_LOG` WHERE user_id IN (SELECT user_id FROM t_user);
SELECT 'AUDIT_LOG (test users)' AS deleted_from, ROW_COUNT() AS row_count;
DELETE FROM `AUDIT_LOG` WHERE @audit_from IS NOT NULL AND created_at >= @audit_from;
SELECT 'AUDIT_LOG (by date)' AS deleted_from, ROW_COUNT() AS row_count;

DELETE FROM `VEHICLE` WHERE vehicle_id IN (SELECT vehicle_id FROM t_vehicle);
SELECT 'VEHICLE' AS deleted_from, ROW_COUNT() AS row_count;
DELETE FROM `USER` WHERE user_id IN (SELECT user_id FROM t_user);
SELECT 'USER' AS deleted_from, ROW_COUNT() AS row_count;

-- Тестові тарифи, зони й типи видаляються лише тоді, коли на них більше ніщо не посилається
DELETE FROM `TARIFF`
WHERE tariff_id > 3
  AND (tariff_name LIKE 'QA%' OR tariff_name LIKE 'ТЕСТ%')
  AND NOT EXISTS (SELECT 1 FROM `TRIP` t WHERE t.tariff_id = `TARIFF`.tariff_id);
SELECT 'TARIFF' AS deleted_from, ROW_COUNT() AS row_count;

DELETE FROM `ZONE`
WHERE zone_id > 5
  AND (zone_name LIKE 'QA%' OR zone_name LIKE 'ТЕСТ%')
  AND NOT EXISTS (SELECT 1 FROM `TRIP` t
                  WHERE t.start_zone_id = `ZONE`.zone_id OR t.end_zone_id = `ZONE`.zone_id);
SELECT 'ZONE' AS deleted_from, ROW_COUNT() AS row_count;

DELETE FROM `VEHICLE_TYPE`
WHERE type_id > 3
  AND type_name LIKE 'QA%'
  AND NOT EXISTS (SELECT 1 FROM `VEHICLE` v WHERE v.type_id = `VEHICLE_TYPE`.type_id);
SELECT 'VEHICLE_TYPE' AS deleted_from, ROW_COUNT() AS row_count;

-- ===== Що залишиться =====
SELECT (SELECT COUNT(*) FROM `USER`) AS users_left,
       (SELECT COUNT(*) FROM `VEHICLE`) AS vehicles_left,
       (SELECT COUNT(*) FROM `TARIFF`) AS tariffs_left,
       (SELECT COUNT(*) FROM `ZONE`) AS zones_left,
       (SELECT COUNT(*) FROM `VEHICLE_TYPE`) AS types_left;

-- Перевірка п. 21: унікальний індекс і успішні платежі
SHOW INDEX FROM `PAYMENT`;   -- шукайте рядок з Non_unique = 0 на successful_trip_id
SELECT payment_status, COUNT(*) AS payments, SUM(amount) AS total
FROM `PAYMENT` GROUP BY payment_status;
SELECT successful_trip_id, COUNT(*) AS duplicates
FROM `PAYMENT` WHERE successful_trip_id IS NOT NULL
GROUP BY successful_trip_id HAVING COUNT(*) > 1;   -- має бути порожньо

ROLLBACK;   -- <== після перевірки замініть на COMMIT;

SET SQL_SAFE_UPDATES = @old_safe;
