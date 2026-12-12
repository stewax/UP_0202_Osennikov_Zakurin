# REST API ПедКадры

Запустите MySQL и задайте переменную окружения `ConnectionStrings__DefaultConnection` для базы `teacher_hiring`. Из корня ветки `api` или `release` выполните `dotnet run --project TeacherHiring.Api --launch-profile http`. Для разработки доступны [Swagger UI](http://localhost:5150/swagger/index.html) и [спецификация OpenAPI](http://localhost:5150/swagger/v1/swagger.json). Используйте доверенное HTTPS-соединение для реальных учётных данных.

| Запрос | Назначение |
| --- | --- |
| `GET /api/config` | Проверить готовность организации и доступность ИИ |
| `POST /api/auth/candidate/register` | Зарегистрировать кандидата |
| `POST /api/auth/{profile}/login` | Войти с полями `login` и `password` для профиля `candidate`, `organization` или `employee` |
| `POST /api/auth/change-password` | Сменить пароль |
| `GET /api/vacancies`, `POST /api/vacancies` | Получить вакансии или создать вакансию |
| `POST /api/resumes`, `POST /api/applications` | Сохранить резюме или отправить отклик |
| `POST /api/testattempts`, `POST /api/interviews` | Назначить тест или собеседование |
| `POST /api/applications/{id}/hire` | Оформить приём по отклику |
| `GET /api/employees/{id}` | Открыть полную карточку сотрудника от имени организации |
| `POST /api/integration/employee` | Проверить логин и пароль сотрудника, получить его идентификаторы, ФИО и должность |

Для защищённых запросов передайте значение `token` из ответа при входе в заголовке `Authorization: Bearer <token>`. Код 400 означает ошибку входных данных, 401 — необходимость авторизации, 403 — недостаточные права, 404 — отсутствие записи, 409 — конфликт изменений.

## Справочник

Запросы `GET /api/employees` и `GET /api/integration/employees/by-position?position=Администратор` доступны без входа. В открытом ответе есть только `employeeId`, `fullName` и `position`. Второй запрос ищет по части должности среди действующих сотрудников. Регистр и крайние пробелы запроса не влияют на поиск. Длина строки после обрезки пробелов должна быть от 1 до 150 символов. Если совпадений нет, ответ содержит `[]`.
