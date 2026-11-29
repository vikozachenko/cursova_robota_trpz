-- Міграція 02: примусове завершення поїздки оператором.
-- Запускається ВРУЧНУ під користувачем з правом ALTER (наприклад, root). Перед запуском зробіть резервну копію БД.
--   mysql -u root -p micromobility_sharing_v2 < sql/02_trip_operator_end.sql
-- Скрипт запускається один раз.

-- 1) Хто і чому завершив поїздку (NULL — поїздку завершив сам користувач).
--    Зовнішній ключ без ON UPDATE CASCADE: MySQL забороняє такі стовпці в CHECK-обмеженнях.
ALTER TABLE `TRIP`
  ADD COLUMN `ended_by_user_id` bigint DEFAULT NULL AFTER `status`,
  ADD COLUMN `end_reason` varchar(255) DEFAULT NULL AFTER `ended_by_user_id`,
  ADD KEY `idx_trip_ended_by` (`ended_by_user_id`),
  ADD CONSTRAINT `fk_trip_ended_by` FOREIGN KEY (`ended_by_user_id`) REFERENCES `USER` (`user_id`) ON DELETE RESTRICT;

-- 2) Для примусово завершеної поїздки зона завершення може бути невідомою (транспорт поза зонами).
ALTER TABLE `TRIP` DROP CHECK `chk_trip_completion_fields`;

ALTER TABLE `TRIP`
  ADD CONSTRAINT `chk_trip_completion_fields` CHECK (
    (`status` = 'active' AND `end_time` IS NULL AND `total_cost` IS NULL)
    OR (`status` = 'completed' AND `end_time` IS NOT NULL AND `end_latitude` IS NOT NULL
        AND `end_longitude` IS NOT NULL AND `total_cost` IS NOT NULL
        AND (`end_zone_id` IS NOT NULL OR `ended_by_user_id` IS NOT NULL))),
  ADD CONSTRAINT `chk_trip_forced_end` CHECK (
    `ended_by_user_id` IS NULL OR (`status` = 'completed' AND `end_reason` IS NOT NULL));
