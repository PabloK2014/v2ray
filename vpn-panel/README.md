# VPN Panel

## Деплой сервера

```bash
cd vpn-panel/server
cp .env.example .env
# Отредактируй .env — поставь свой ADMIN_TOKEN

pip install -r requirements.txt
python app.py
```

Для продакшена используй gunicorn + nginx:
```bash
pip install gunicorn
gunicorn -w 2 -b 0.0.0.0:5000 app:app
```

## Настройка клиента (v2rayN)

В файле `v2rayN/ServiceLib/Manager/ManagedSubscriptionManager.cs` замени:
```csharp
public static readonly string ServerBaseUrl = "https://YOUR_SERVER_URL";
```
на адрес своего сервера, например:
```csharp
public static readonly string ServerBaseUrl = "https://vpn.mysite.com";
```

Затем собери проект и раздай друзьям.

## Использование панели

Открой `vpn-panel/frontend/index.html` в браузере (или положи на сервер рядом с бэкендом).

- Введи токен из `.env` → войди
- Создай пользователей (кирилл, вася, и т.д.)
- Вставь URI серверов и нажми "Добавить"
- Чтобы обновить серверы у всех — выбери пользователя → "Заменить все серверы"

## API эндпоинты

| Метод | URL | Описание |
|-------|-----|----------|
| GET | /sub/{username} | Подписка для клиента (base64) |
| GET | /check/{username} | Проверка существования пользователя |
| GET | /api/users | Список пользователей |
| POST | /api/users | Создать пользователя |
| DELETE | /api/users/{id} | Удалить пользователя |
| GET | /api/users/{id}/configs | Список серверов |
| POST | /api/users/{id}/configs | Добавить серверы |
| PUT | /api/users/{id}/configs | Заменить все серверы |
| DELETE | /api/configs/{id} | Удалить один сервер |
