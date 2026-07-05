import base64
import os
from urllib.parse import unquote

from dotenv import load_dotenv
from flask import Flask, jsonify, request, abort
from flask_cors import CORS

from models import db, User, Config

load_dotenv()

app = Flask(__name__)
app.config["SQLALCHEMY_DATABASE_URI"] = os.getenv("DATABASE_URL", "sqlite:///vpn.db")
app.config["SQLALCHEMY_TRACK_MODIFICATIONS"] = False

# Простой токен для защиты API панели (задай в .env или поменяй здесь)
ADMIN_TOKEN = os.getenv("ADMIN_TOKEN", "changeme")

CORS(app)
db.init_app(app)

with app.app_context():
    db.create_all()


def require_admin(f):
    """Декоратор: проверяет токен администратора в заголовке Authorization."""
    from functools import wraps

    @wraps(f)
    def decorated(*args, **kwargs):
        token = request.headers.get("Authorization", "")
        if token != f"Bearer {ADMIN_TOKEN}":
            abort(401)
        return f(*args, **kwargs)

    return decorated


# ---------------------------------------------------------------------------
# Публичный эндпоинт — клиент v2rayN обращается сюда
# ---------------------------------------------------------------------------

@app.get("/sub/<username>")
def subscription(username):
    """
    Возвращает подписку для пользователя в формате base64.
    v2rayN скачивает это и парсит каждую строку как отдельный сервер.
    """
    # Поддержка кириллицы — браузер/клиент может передать URL-encoded имя
    username = unquote(username)
    user = User.query.filter_by(username=username).first()
    if not user:
        abort(404)

    uris = "\n".join(c.uri for c in user.configs)
    encoded = base64.b64encode(uris.encode("utf-8")).decode("utf-8")
    return encoded, 200, {"Content-Type": "text/plain; charset=utf-8"}


@app.get("/check/<username>")
def check_user(username):
    """
    Клиент проверяет существование пользователя перед сохранением имени.
    Возвращает 200 если пользователь есть, 404 если нет.
    """
    username = unquote(username)
    user = User.query.filter_by(username=username).first()
    if not user:
        abort(404)
    return jsonify({"username": user.username, "config_count": len(user.configs)})


# ---------------------------------------------------------------------------
# API для веб-панели (требует токен)
# ---------------------------------------------------------------------------

@app.get("/api/users")
@require_admin
def list_users():
    users = User.query.order_by(User.created_at.desc()).all()
    return jsonify([u.to_dict() for u in users])


@app.post("/api/users")
@require_admin
def create_user():
    data = request.json
    username = (data.get("username") or "").strip()
    if not username:
        return jsonify({"error": "username required"}), 400
    if User.query.filter_by(username=username).first():
        return jsonify({"error": "user already exists"}), 409
    user = User(username=username)
    db.session.add(user)
    db.session.commit()
    return jsonify(user.to_dict()), 201


@app.delete("/api/users/<int:user_id>")
@require_admin
def delete_user(user_id):
    user = User.query.get_or_404(user_id)
    db.session.delete(user)
    db.session.commit()
    return "", 204


@app.get("/api/users/<int:user_id>/configs")
@require_admin
def list_configs(user_id):
    user = User.query.get_or_404(user_id)
    return jsonify([c.to_dict() for c in user.configs])


@app.post("/api/users/<int:user_id>/configs")
@require_admin
def add_configs(user_id):
    """
    Принимает массив URI или одну большую строку с несколькими URI через перенос строки.
    Добавляет только те, которых ещё нет у этого пользователя.
    """
    user = User.query.get_or_404(user_id)
    data = request.json

    raw = data.get("uris", "")
    if isinstance(raw, list):
        lines = raw
    else:
        lines = [l.strip() for l in raw.splitlines() if l.strip()]

    added = []
    for uri in lines:
        if not uri:
            continue
        # Не дублируем
        if Config.query.filter_by(user_id=user_id, uri=uri).first():
            continue
        # Вытаскиваем remarks из #... в конце URI
        remarks = ""
        if "#" in uri:
            remarks = unquote(uri.split("#", 1)[1])
        c = Config(user_id=user_id, uri=uri, remarks=remarks)
        db.session.add(c)
        added.append(uri)

    db.session.commit()
    return jsonify({"added": len(added)}), 201


@app.put("/api/users/<int:user_id>/configs")
@require_admin
def replace_configs(user_id):
    """
    Полностью заменяет все конфиги пользователя новым списком.
    Удобно когда хочешь сразу обновить весь набор серверов.
    """
    user = User.query.get_or_404(user_id)
    data = request.json

    raw = data.get("uris", "")
    if isinstance(raw, list):
        lines = raw
    else:
        lines = [l.strip() for l in raw.splitlines() if l.strip()]

    # Удаляем старые
    Config.query.filter_by(user_id=user_id).delete()

    for uri in lines:
        if not uri:
            continue
        remarks = ""
        if "#" in uri:
            remarks = unquote(uri.split("#", 1)[1])
        db.session.add(Config(user_id=user_id, uri=uri, remarks=remarks))

    db.session.commit()
    return jsonify({"total": len(lines)}), 200


@app.delete("/api/configs/<int:config_id>")
@require_admin
def delete_config(config_id):
    c = Config.query.get_or_404(config_id)
    db.session.delete(c)
    db.session.commit()
    return "", 204


if __name__ == "__main__":
    app.run(host="0.0.0.0", port=int(os.getenv("PORT", 5000)), debug=False)
