-- Міграція 04: не більше одного успішного платежу на поїздку (виправлення N09) на рівні БД.
-- Запускається ВРУЧНУ під root ОДИН раз, після резервної копії:
--   mysql -u root -p micromobility_sharing_v2 < sql/04_payment_one_success.sql

-- 1) Дублі успішних платежів (залишились від першого раунду тестування, поїздка №17) позначаємо як «refunded».
--    Найраніший успішний платіж кожної поїздки лишається успішним; записи не видаляються.
--    Якщо MySQL відповість, що значення 'refunded' недопустиме в стовпці payment_status,
--    замініть його на 'failed' у рядку нижче.
UPDATE `PAYMENT` p
JOIN (SELECT trip_id, MIN(payment_id) AS keep_id FROM `PAYMENT`
      WHERE payment_status = 'successful' GROUP BY trip_id HAVING COUNT(*) > 1) d ON d.trip_id = p.trip_id
SET p.payment_status = 'refunded'
WHERE p.payment_status = 'successful' AND p.payment_id <> d.keep_id;

-- 2) Захист на рівні БД: службовий стовпець має значення trip_id лише для успішних платежів;
--    унікальний індекс забороняє другий успішний платіж за ту саму поїздку (NULL-значення не конфліктують).
--    Застосунок цей стовпець не використовує.
ALTER TABLE `PAYMENT`
  ADD COLUMN `successful_trip_id` bigint GENERATED ALWAYS AS (CASE WHEN `payment_status` = 'successful' THEN `trip_id` ELSE NULL END) STORED,
  ADD UNIQUE KEY `uq_payment_one_success` (`successful_trip_id`);
