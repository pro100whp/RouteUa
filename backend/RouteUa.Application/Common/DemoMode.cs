namespace RouteUa.Application.Common;

// Демо-режим: запуск для розробки (Development) або DEMO_MODE=true у .env (наприклад, на захисті).
// Вмикає кнопки швидкого входу і «Скинути день (демо)» на «Плануванні». У справжньому продакшні — вимкнено.
public record DemoMode(bool IsOn);
