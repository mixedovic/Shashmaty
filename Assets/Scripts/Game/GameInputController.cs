using System;
using Shashmaty.Core;
using Shashmaty.View;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Shashmaty.View
{
    /// <summary>Состояние, которое логика отдаёт контроллеру ввода на текущем кадре.</summary>
    public struct InputState
    {
        public bool CanAct;
        public bool AwaitingPromotion;
        public int SelectedCell;
        public int SelectedId;
        public int[] Allowed;
        public int[] CaptureAllowed;
        public bool CatapultEnabled;
        public bool CatapultAiming;
        public bool CatapultCanLoadSelected;
        public int CatapultSide;
        public bool ShiftHeld;
    }

    /// <summary>
    /// Управление партией: клик по клетке выбирает стоящую на ней фигуру, WASD свободно ведёт её
    /// по всей плоскости поля. Магнит и отправка хода срабатывают только в радиусе допустимой клетки;
    /// на недопустимой клетке фигура просто остаётся, выбор не снимается.
    /// </summary>
    public sealed class GameInputController : MonoBehaviour
    {
        private const float MoveSpeed = 4.4f;
        private const float SnapRadius = 0.29f;
        private const float CatapultSnapRadius = 0.55f;
        // Граница свободного перемещения — край поля (клетки занимают ±4 по X и ±6 по Z),
        // а не только центры крайних клеток.
        private const float EdgeX = 3.67f;
        private const float EdgeZ = 5.67f;

        private GameApp _app;
        private Camera _camera;
        private BoardView _board;

        private int _observedSelected = -2;
        private int _selectedId;
        private int _stepOrigin = -1;
        private bool _hasSelection;
        private float _cooldownUntil;
        private float _clickCooldownUntil;
        private bool _waitingForServer;
        private float _waitingSince;
        private float _dragSentAt;
        private Vector3 _lastSentDrag;
        private int _touchId = -1;
        private int _pendingTouchId = -1;
        private bool _touchDragging;
        private int _catapultTouchId = -1;
        private bool _shiftWasHeld;
        private bool _pinchActive;
        private float _lastPinchDistance;
        private float _lastPinchAngle;
        private bool _suppressSingleTouch;

        public void Initialize(GameApp app, Camera camera, BoardView board)
        {
            _app = app;
            _camera = camera;
            _board = board;
        }

        public void ResetInput()
        {
            _observedSelected = -2;
            _selectedId = 0;
            _stepOrigin = -1;
            _hasSelection = false;
            _waitingForServer = false;
            _cooldownUntil = 0f;
            _clickCooldownUntil = 0f;
            _touchId = -1;
            _pendingTouchId = -1;
            _touchDragging = false;
            _catapultTouchId = -1;
            _shiftWasHeld = false;
            _pinchActive = false;
            _lastPinchDistance = 0f;
            _lastPinchAngle = 0f;
            _suppressSingleTouch = false;
            if (_board != null) _board.SetCatapultAim(-1, -1);
        }

        /// <summary>Гость получил ответ хоста (снимок или ошибку) — снимаем ожидание.</summary>
        public void NotifyServerResponse()
        {
            _waitingForServer = false;
        }

        /// <summary>
        /// Хост отклонил шаг гостя. Это не движение по недопустимой клетке, а корректировка от сервера:
        /// возвращаем вид фигуры к авторитетной исходной клетке; выбор остаётся.
        /// </summary>
        public void NotifyStepRejected(int pieceId, int attemptedCell)
        {
            if (_selectedId != pieceId || _stepOrigin < 0)
            {
                return;
            }
            _waitingForServer = false;
            RestoreRejectedPiece(attemptedCell);
        }

        private void Update()
        {
            if (_app == null || _camera == null || _board == null || !_app.IsGameplayScreen)
            {
                _hasSelection = false;
                _observedSelected = -2;
                return;
            }

            InputState state = _app.GetInputState();
            bool stateChanged = state.SelectedCell != _observedSelected || state.SelectedId != _selectedId;
            if (stateChanged)
            {
                _observedSelected = state.SelectedCell;
                _selectedId = state.SelectedId;
                _stepOrigin = state.SelectedCell >= 0 ? state.SelectedCell : -1;
                _hasSelection = state.SelectedCell >= 0;
                if (!_hasSelection)
                {
                    _touchId = -1;
                    _pendingTouchId = -1;
                    _touchDragging = false;
                }
                _waitingForServer = false;
                _cooldownUntil = Time.unscaledTime + 0.05f;
            }

            if (_waitingForServer && Time.unscaledTime - _waitingSince > 2.2f)
            {
                // Сеть не ответила вовремя — возвращаем вид к последней подтверждённой клетке.
                _waitingForServer = false;
                RestoreRejectedPiece(-1);
            }

            // Pinch-to-zoom двумя пальцами. Пока на экране два и более пальца, одиночный
            // drag/прицеливание/выстрел не обрабатываются: это защищает от случайного
            // хода или выстрела во время жеста масштаба. После pinch оставшийся палец
            // игнорируется до полного поднятия всех пальцев.
            int touchCount = Input.touchCount;
            if (touchCount < 2)
            {
                _pinchActive = false;
                _lastPinchDistance = 0f;
                _lastPinchAngle = 0f;
            }
            if (touchCount == 0)
            {
                _suppressSingleTouch = false;
            }
            else if (touchCount >= 2)
            {
                HandlePinch();
                _suppressSingleTouch = true;
                _touchId = -1;
                _pendingTouchId = -1;
                _touchDragging = false;
                _catapultTouchId = -1;
                _board.SetCatapultAim(-1, -1);
                _shiftWasHeld = state.ShiftHeld;
                return;
            }
            else if (_suppressSingleTouch)
            {
                _shiftWasHeld = state.ShiftHeld;
                return;
            }
            // ПК: колесо мыши меняет тот же масштаб камеры (вокруг центра поля).
            if (!Application.isMobilePlatform && Application.platform != RuntimePlatform.Android
                && Mathf.Abs(Input.mouseScrollDelta.y) > 0.001f
                && (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
            {
                _app.ZoomBy(1f + Input.mouseScrollDelta.y * 0.08f);
            }

            if (state.CatapultAiming && !_waitingForServer)
            {
                // Заряженная шашка: обычные ходы/выбор отключены; на ПК мышь наводит и клик
                // стреляет, на Android палец тянет от заряженной катапульты, отпускание — выстрел.
                UpdateCatapultAim(state);
                return;
            }
            if (!state.CatapultAiming)
            {
                _board.SetCatapultAim(-1, -1);
                _catapultTouchId = -1;
            }

            // Android/iOS: касание и перетаскивание пальцем. На ПК touchCount = 0 и работает
            // прежняя ветка мыши/WASD.
            if (Input.touchCount > 0)
            {
                UpdateTouchInput(state);
                _shiftWasHeld = state.ShiftHeld;
                return;
            }
            // Отпустили экранную кнопку Shift: как и клавиатурный Shift на ПК, сразу
            // срабатывает магнит, если отпущенная фигура оказалась рядом с доступной клеткой.
            if (_hasSelection && _shiftWasHeld && !state.ShiftHeld && !_waitingForServer
                && state.CanAct && !state.AwaitingPromotion && Time.unscaledTime >= _cooldownUntil)
            {
                PieceView shiftView = _board.GetPieceView(_selectedId);
                if (shiftView != null) TrySnapToAllowed(shiftView, state);
            }
            _shiftWasHeld = state.ShiftHeld;

            if (!_hasSelection)
            {
                if (state.CanAct && !state.AwaitingPromotion && Time.unscaledTime >= _clickCooldownUntil)
                {
                    TrySelectByClick();
                }
                return;
            }

            PieceView view = _board.GetPieceView(_selectedId);
            if (view == null)
            {
                return;
            }

            if (_waitingForServer)
            {
                return;
            }
            if (!state.CanAct || state.AwaitingPromotion || Time.unscaledTime < _cooldownUntil)
            {
                return;
            }

            DriveWithWasd(view, state);
        }

        /// <summary>
        /// Масштаб по расстоянию между двумя пальцами: разведение увеличивает (ZoomBy > 1),
        /// сведение уменьшает. StageView ограничивает итог диапазоном 0.85…1.35 и меняет
        /// расстояние камеры до центра поля, так что поле всегда остаётся в кадре.
        /// </summary>
        private void HandlePinch()
        {
            if (Input.touchCount < 2) return;
            Vector2 delta = Input.GetTouch(1).position - Input.GetTouch(0).position;
            float distance = delta.magnitude;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            if (!_pinchActive)
            {
                _pinchActive = true;
                _lastPinchDistance = Mathf.Max(1f, distance);
                _lastPinchAngle = angle;
                return;
            }
            if (_lastPinchDistance > 1f && distance > 1f)
            {
                float factor = Mathf.Clamp(distance / _lastPinchDistance, 0.80f, 1.25f);
                _app.ZoomBy(factor);
            }
            // Вращение двумя пальцами: угол вектора между пальцами меняет ориентацию
            // камеры вокруг центра поля. Работает одновременно с pinch-масштабом.
            if (Mathf.Abs(angle) > 0.001f)
            {
                float deltaAngle = Mathf.DeltaAngle(_lastPinchAngle, angle);
                if (Mathf.Abs(deltaAngle) > 0.01f)
                {
                    _app.RotateBy(Mathf.Clamp(deltaAngle, -12f, 12f));
                }
            }
            _lastPinchAngle = angle;
            _lastPinchDistance = Mathf.Max(1f, distance);
        }

        /// <summary>Клетка поля под мышью (только коллайдеры клеток). Вне поля — -1.</summary>
        private int CellUnderMouse()
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return -1;
            Physics.SyncTransforms();
            Ray ray = _camera.ScreenPointToRay(Input.mousePosition);
            RaycastHit[] hits = Physics.RaycastAll(ray, 140f);
            if (hits == null || hits.Length == 0) return -1;
            CellMarker best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null) continue;
                CellMarker candidate = hits[i].collider.GetComponentInParent<CellMarker>();
                if (candidate != null && hits[i].distance < bestDistance)
                {
                    bestDistance = hits[i].distance;
                    best = candidate;
                }
            }
            return best != null ? best.Index : -1;
        }

        private int CellAtScreen(Vector2 screenPos)
        {
            Physics.SyncTransforms();
            Ray ray = _camera.ScreenPointToRay(screenPos);
            RaycastHit[] hits = Physics.RaycastAll(ray, 140f);
            if (hits == null || hits.Length == 0) return -1;
            CellMarker best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null) continue;
                CellMarker candidate = hits[i].collider.GetComponentInParent<CellMarker>();
                if (candidate != null && hits[i].distance < bestDistance)
                {
                    bestDistance = hits[i].distance;
                    best = candidate;
                }
            }
            return best != null ? best.Index : -1;
        }

        private static bool TouchOverUi(int fingerId)
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(fingerId);
        }

        /// <summary>
        /// Прицеливание катапульты. На ПК — мышь наводит, клик стреляет. На Android — тап по
        /// заряженной катапульте начинает прицеливание, палец тянется по полю (направление и
        /// натяжение = расстояние от катапульты), отпускание пальца = выстрел. Трейсер общий.
        /// </summary>
        private void UpdateCatapultAim(InputState state)
        {
            if (Application.isMobilePlatform || Application.platform == RuntimePlatform.Android)
            {
                UpdateCatapultAimTouch(state);
                return;
            }
            int aimed = CellUnderMouse();
            int landing;
            if (aimed >= 0 && _app.TryResolveCatapultTarget(aimed, out landing))
            {
                _board.SetCatapultAim(aimed, landing);
                if (Input.GetMouseButtonDown(0) && Time.unscaledTime >= _clickCooldownUntil)
                {
                    _clickCooldownUntil = Time.unscaledTime + 0.16f;
                    bool localAuthority = _app.AppliesLocally;
                    if (_app.RequestCatapultFire(aimed) && !localAuthority)
                    {
                        _waitingForServer = true;
                        _waitingSince = Time.unscaledTime;
                    }
                }
            }
            else
            {
                _board.SetCatapultAim(-1, -1);
            }
        }

        private void UpdateCatapultAimTouch(InputState state)
        {
            if (Input.touchCount == 0)
            {
                _catapultTouchId = -1;
                _board.SetCatapultAim(-1, -1);
                return;
            }
            Touch touch = default(Touch);
            bool found = false;
            for (int i = 0; i < Input.touchCount; i++)
            {
                if (Input.GetTouch(i).fingerId == _catapultTouchId)
                {
                    touch = Input.GetTouch(i);
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                float lx, lz;
                CatapultRules.LaunchPoint((PlayerColor)state.CatapultSide, out lx, out lz);
                Vector3 catapultScreen = _camera.WorldToScreenPoint(new Vector3(lx, 0.45f, lz));
                float radius = Mathf.Max(110f, Screen.height * 0.16f);
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch candidate = Input.GetTouch(i);
                    if (candidate.phase != TouchPhase.Began || TouchOverUi(candidate.fingerId)) continue;
                    if (((Vector2)candidate.position - (Vector2)catapultScreen).sqrMagnitude <= radius * radius)
                    {
                        _catapultTouchId = candidate.fingerId;
                        touch = candidate;
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    _board.SetCatapultAim(-1, -1);
                    return;
                }
            }
            int aimed = CellAtScreen(touch.position);
            int landing = -1;
            bool valid = aimed >= 0 && _app.TryResolveCatapultTarget(aimed, out landing);
            if (valid) _board.SetCatapultAim(aimed, landing);
            else _board.SetCatapultAim(-1, -1);
            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
            {
                bool fire = touch.phase == TouchPhase.Ended && valid && Time.unscaledTime >= _clickCooldownUntil;
                _catapultTouchId = -1;
                _board.SetCatapultAim(-1, -1);
                if (fire)
                {
                    _clickCooldownUntil = Time.unscaledTime + 0.16f;
                    bool localAuthority = _app.AppliesLocally;
                    if (_app.RequestCatapultFire(aimed) && !localAuthority)
                    {
                        _waitingForServer = true;
                        _waitingSince = Time.unscaledTime;
                    }
                }
            }
        }

        /// <summary>Тач-выбор/перетаскивание выбранной фигуры одним пальцем.</summary>
        private void UpdateTouchInput(InputState state)
        {
            Touch touch = default(Touch);
            bool found = false;
            // Активный/ожидающий палец имеет приоритет.
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch c = Input.GetTouch(i);
                if (c.fingerId == _touchId || c.fingerId == _pendingTouchId)
                {
                    touch = c;
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch c = Input.GetTouch(i);
                    if (c.phase == TouchPhase.Began && !TouchOverUi(c.fingerId))
                    {
                        touch = c;
                        found = true;
                        break;
                    }
                }
            }
            if (!found) return;

            if (!_hasSelection)
            {
                if (touch.phase == TouchPhase.Began && state.CanAct && !state.AwaitingPromotion
                    && Time.unscaledTime >= _clickCooldownUntil && !TouchOverUi(touch.fingerId))
                {
                    int cell = CellAtScreen(touch.position);
                    if (cell >= 0 && _app.HasPieceAt(cell))
                    {
                        _clickCooldownUntil = Time.unscaledTime + 0.10f;
                        _app.RequestSelect(cell);
                        _pendingTouchId = touch.fingerId;
                    }
                }
                return;
            }

            // Палец на кнопке Shift/чате не должен уводить выбранную фигуру.
            if (touch.fingerId != _touchId && TouchOverUi(touch.fingerId)) return;
            PieceView view = _board.GetPieceView(_selectedId);
            if (view == null) return;
            if (_waitingForServer || !state.CanAct || state.AwaitingPromotion) return;

            if (_touchId < 0 && (touch.fingerId == _pendingTouchId || touch.phase == TouchPhase.Began))
            {
                _touchId = touch.fingerId;
                _touchDragging = true;
                _pendingTouchId = -1;
            }
            if (_touchId != touch.fingerId) return;
            if (Time.unscaledTime < _cooldownUntil) return;

            if (touch.phase == TouchPhase.Began || touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
            {
                if (_touchDragging) TryMovePieceToFinger(view, touch.position, state);
            }
            else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
            {
                if (_touchDragging) TryMovePieceToFinger(view, touch.position, state);
                _touchId = -1;
                _touchDragging = false;
                _pendingTouchId = -1;
            }
        }

        /// <summary>Ведёт выбранную фигуру к точке пальца на плоскости поля (аналог WASD).</summary>
        private void TryMovePieceToFinger(PieceView view, Vector2 screenPos, InputState state)
        {
            if (view == null) return;
            Ray ray = _camera.ScreenPointToRay(screenPos);
            if (Mathf.Abs(ray.direction.y) < 0.00001f) return;
            float distance = (0.02f - ray.origin.y) / ray.direction.y;
            if (distance <= 0f) return;
            Vector3 world = ray.origin + ray.direction * distance;
            float maxX = state.CatapultEnabled ? 6.05f : EdgeX;
            float edgeZ = state.CatapultEnabled ? CatapultRules.LaunchZ + 0.25f : EdgeZ;
            world.x = Mathf.Clamp(world.x, -EdgeX, maxX);
            world.z = Mathf.Clamp(world.z, -edgeZ, edgeZ);
            world.y = 0f;
            view.transform.position = world;
            SendDragThrottled(world);
            if (TryLoadCatapultFromTouch(view, state)) return;
            if (!state.ShiftHeld) TrySnapToAllowed(view, state);
        }

        private void TrySelectByClick()
        {
            if (!Input.GetMouseButtonDown(0))
            {
                return;
            }
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }
            Physics.SyncTransforms();
            Ray ray = _camera.ScreenPointToRay(Input.mousePosition);
            // Выбор идёт только по коллайдерам клеток. Коллайдеров у 3D-моделей фигур нет,
            // но даже при появлении посторонних коллайдеров учитываем только CellMarker.
            RaycastHit[] hits = Physics.RaycastAll(ray, 120f);
            if (hits == null || hits.Length == 0)
            {
                return;
            }
            CellMarker marker = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider hitCollider = hits[i].collider;
                if (hitCollider == null)
                {
                    continue;
                }
                CellMarker candidate = hitCollider.GetComponentInParent<CellMarker>();
                if (candidate != null && hits[i].distance < bestDistance)
                {
                    bestDistance = hits[i].distance;
                    marker = candidate;
                }
            }
            if (marker == null)
            {
                return;
            }
            // Клик по пустой клетке игнорируется: выбирать нечего.
            if (!_app.HasPieceAt(marker.Index))
            {
                return;
            }
            _clickCooldownUntil = Time.unscaledTime + 0.10f;
            _app.RequestSelect(marker.Index);
        }

        private void DriveWithWasd(PieceView view, InputState state)
        {
            float h = (Input.GetKey(GameSettings.KeyRight) ? 1f : 0f) - (Input.GetKey(GameSettings.KeyLeft) ? 1f : 0f);
            float v = (Input.GetKey(GameSettings.KeyUp) ? 1f : 0f) - (Input.GetKey(GameSettings.KeyDown) ? 1f : 0f);
            if (h != 0f || v != 0f)
            {
                Vector3 forward = _camera.transform.forward;
                forward.y = 0f;
                forward.Normalize();
                Vector3 right = _camera.transform.right;
                right.y = 0f;
                right.Normalize();
                Vector3 dir = forward * v + right * h;
                if (dir.sqrMagnitude > 1f) dir.Normalize();
                Vector3 pos = view.transform.position + dir * (MoveSpeed * Time.deltaTime);
                // С модификатором «Катапульта» правая граница расширена до катапульты за полем;
                // на доступные клетки это не влияет — они по-прежнему только внутри поля.
                pos.x = Mathf.Clamp(pos.x, -EdgeX, state.CatapultEnabled ? 6.05f : EdgeX);
                // Катапульта снизу/сверху по центру: граница по Z расширена до неё.
                float edgeZ = state.CatapultEnabled ? CatapultRules.LaunchZ + 0.25f : EdgeZ;
                pos.z = Mathf.Clamp(pos.z, -edgeZ, edgeZ);
                pos.y = 0f;
                view.transform.position = pos;
                SendDragThrottled(view.transform.position);
            }

            if (TryLoadCatapultFromTouch(view, state)) return;

            // Пока зажат LeftShift или RightShift, магнит отключён: фигура свободно проходит
            // сквозь доступные клетки и не примагничивается. После отпускания Shift обычный
            // снап снова сработает в этом же кадре, даже если WASD уже не удерживаются.
            bool shiftHeld = Input.GetKey(GameSettings.KeyShift) || state.ShiftHeld;
            if (shiftHeld)
            {
                return;
            }
            TrySnapToAllowed(view, state);
        }

        /// <summary>
        /// Заряжание в СВОЮ катапульту при доведении выбранной шашки до неё (WASD или палец).
        /// Чужая катапульта не принимает шашку: проверяется только точка своей стороны.
        /// </summary>
        private bool TryLoadCatapultFromTouch(PieceView view, InputState state)
        {
            if (view == null || !state.CatapultEnabled || !state.CatapultCanLoadSelected) return false;
            float lx, lz;
            CatapultRules.LaunchPoint((PlayerColor)state.CatapultSide, out lx, out lz);
            Vector3 pos = view.transform.position;
            if (Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(lx, lz)) > CatapultSnapRadius) return false;
            bool loadLocally = _app.AppliesLocally;
            if (!_app.RequestCatapultLoad(state.SelectedCell)) return false;
            if (!loadLocally)
            {
                _waitingForServer = true;
                _waitingSince = Time.unscaledTime;
            }
            _hasSelection = false;
            _observedSelected = -2;
            _touchId = -1;
            _pendingTouchId = -1;
            _touchDragging = false;
            _board.SetCatapultAim(-1, -1);
            return true;
        }

        /// <summary>Снап отпущенной/ведомой фигуры к допустимой клетке в радиусе SnapRadius.</summary>
        private bool TrySnapToAllowed(PieceView view, InputState state)
        {
            if (view == null) return false;
            Vector3 flat = new Vector3(view.transform.position.x, 0f, view.transform.position.z);
            int targetCell = -1;
            float bestDistance = SnapRadius;
            if (state.Allowed != null)
            {
                for (int i = 0; i < state.Allowed.Length; i++)
                {
                    int cell = state.Allowed[i];
                    if (cell == _stepOrigin) continue;
                    Vector3 centerForAllowed = BoardView.CellToWorld(cell);
                    centerForAllowed.y = 0f;
                    float distance = Vector3.Distance(flat, centerForAllowed);
                    if (distance <= bestDistance)
                    {
                        bestDistance = distance;
                        targetCell = cell;
                    }
                }
            }
            if (targetCell < 0) return false;
            Vector3 center = BoardView.CellToWorld(targetCell);
            view.transform.position = new Vector3(center.x, 0f, center.z);
            SendDragImmediate(view.transform.position);
            _cooldownUntil = Time.unscaledTime + 0.16f;
            bool localAuthority = _app.AppliesLocally;
            bool requestSent = _app.RequestStep(_stepOrigin, targetCell, _selectedId);
            if (requestSent)
            {
                if (!localAuthority)
                {
                    _waitingForServer = true;
                    _waitingSince = Time.unscaledTime;
                }
                _touchId = -1;
                _touchDragging = false;
                _pendingTouchId = -1;
            }
            else
            {
                RestoreRejectedPiece(targetCell);
            }
            return true;
        }

        /// <summary>Мгновенно возвращает вид отклонённой фигуры к подтверждённой исходной клетке.</summary>
        private void RestoreRejectedPiece(int attemptedCell)
        {
            PieceView view = _board.GetPieceView(_selectedId);
            if (view == null || _stepOrigin < 0)
            {
                return;
            }
            Vector3 origin = BoardView.CellToWorld(_stepOrigin);
            origin.y = 0f;
            view.transform.position = origin;
            _cooldownUntil = Time.unscaledTime + 0.18f;
            if (attemptedCell >= 0)
            {
                _board.ShowInvalid(attemptedCell);
            }
            SendDragImmediate(origin);
        }

        private void SendDragThrottled(Vector3 pos)
        {
            if (Time.unscaledTime - _dragSentAt < 0.05f)
            {
                return;
            }
            SendDragImmediate(pos);
        }

        private void SendDragImmediate(Vector3 pos)
        {
            _dragSentAt = Time.unscaledTime;
            _lastSentDrag = pos;
            _app.SendDrag(_selectedId, pos);
        }
    }
}
