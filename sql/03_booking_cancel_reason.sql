-- Міграція 03: причина скасування бронювання оператором (виправлення B20).
-- Запускається ВРУЧНУ під користувачем з правом ALTER (наприклад, root) ОДИН раз, після 02_trip_operator_end.sql.
--   mysql -u root -p micromobility_sharing_v2 < sql/03_booking_cancel_reason.sql

ALTER TABLE `BOOKING`
  ADD COLUMN `cancelled_by_user_id` bigint DEFAULT NULL AFTER `status`,
  ADD COLUMN `cancel_reason` varchar(255) DEFAULT NULL AFTER `cancelled_by_user_id`,
  ADD KEY `idx_booking_cancelled_by` (`cancelled_by_user_id`),
  ADD CONSTRAINT `fk_booking_cancelled_by` FOREIGN KEY (`cancelled_by_user_id`) REFERENCES `USER` (`user_id`) ON DELETE RESTRICT;
