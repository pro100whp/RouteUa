// Типи DTO, які повертає API (дзеркало класів з RouteUa.Application/Dtos).

export interface CurrentUser {
  id: number;
  login: string;
  fullName: string;
  role: string;
  roleName: string;
  businessId: number | null;
  businessName: string | null;
  courierId: number | null;
}

export interface LoginResponse {
  token: string;
  expiresAt: string;
  user: CurrentUser;
}

// Кнопка швидкого входу в демо-режимі.
export interface DemoAccount {
  login: string;
  password: string;
  label: string;
  fullName: string;
  role: string;
}

export interface DatabaseHealth {
  status: string;
  ordersCount: number | null;
  error: string | null;
}

// --- Довідники ---
export interface Lookup {
  id: number;
  code: string;
  name: string;
}

export interface Courier {
  id: number;
  fullName: string;
  phone: string;
  isActive: boolean;
  login: string | null;
  defaultShiftStart: string; // «09:00:00» — типова зміна
  defaultShiftEnd: string;
  defaultVehicleId: number | null;
  defaultVehicleName: string | null;
}

export interface Vehicle {
  id: number;
  vehicleTypeId: number;
  vehicleTypeName: string;
  name: string;
  plateNumber: string | null;
  capacityKg: number;
  capacitySeats: number;
  fuelPer100Km: number | null;
  isActive: boolean;
}

export interface Product {
  id: number;
  name: string;
  unitWeightKg: number;
  price: number;
  isActive: boolean;
}

// --- Адреси й клієнти ---
export type RiverBank = 'Left' | 'Right';

export interface Address {
  id: number;
  city: string;
  street: string;
  house: string;
  latitude: number;
  longitude: number;
  floors: number | null;
  hasLift: boolean;
  riverBank: RiverBank | null;
  customerAddressCount: number;
}

export interface CustomerListItem {
  id: number;
  fullName: string;
  phone: string;
  note: string | null;
  addressCount: number;
  defaultAddress: string | null;
}

export interface CustomerAddress {
  id: number;
  addressId: number;
  street: string;
  house: string;
  riverBank: RiverBank | null;
  hasLift: boolean;
  label: string | null;
  entrance: string | null;
  floor: number;
  apartment: string | null;
  isDefault: boolean;
  fullText: string;
}

export interface Customer {
  id: number;
  fullName: string;
  phone: string;
  note: string | null;
  addresses: CustomerAddress[];
}

// --- Замовлення ---
export interface OrderListItem {
  id: number;
  deliveryDate: string;
  windowFrom: string | null;
  windowTo: string | null;
  customerName: string;
  customerPhone: string;
  street: string;
  house: string;
  apartment: string | null;
  floor: number;
  hasLift: boolean;
  riverBank: RiverBank | null;
  totalWeightKg: number;
  totalItems: number;
  totalPrice: number;
  statusCode: string | null;
  statusName: string | null;
  latitude: number;
  longitude: number;
  source: string;          // Manual, Import, Recurring (регулярне), Retry (повторна спроба)
  retryNumber: number;     // 0 — звичайне, 1..2 — номер повторної спроби
}

export interface OrderItem {
  productId: number;
  productName: string;
  quantity: number;
  unitPrice: number;
  unitWeightKg: number;
}

export interface Order {
  id: number;
  customerId: number;
  customerName: string;
  customerAddressId: number;
  addressText: string;
  deliveryDate: string;
  windowFrom: string | null;
  windowTo: string | null;
  comment: string | null;
  source: string;
  statusCode: string;
  statusName: string;
  canEdit: boolean;
  items: OrderItem[];
  trackingToken: string | null;   // посилання для клієнта: /t/{токен}
  retryNumber: number;
}

export interface OrderStatusHistory {
  statusCode: string;
  statusName: string;
  changedAt: string;
  changedBy: string | null;
  reason: string | null;
}

// --- Імпорт ---
export interface ImportItem {
  productId: number;
  productName: string;
  quantity: number;
}

export interface ImportRow {
  rowNumber: number;
  deliveryDate: string | null;
  phone: string;
  customerName: string | null;
  street: string;
  house: string;
  entrance: string | null;
  floor: number;
  apartment: string | null;
  windowFrom: string | null;
  windowTo: string | null;
  comment: string | null;
  items: ImportItem[];
  errors: string[];
  warnings: string[];
}

export interface ImportPreview {
  rows: ImportRow[];
  fileErrors: string[];
  validCount: number;
  errorCount: number;
}

export interface ImportResult {
  createdOrders: number;
  createdCustomers: number;
  createdAddresses: number;
  failed: { rowNumber: number; error: string }[];
}

// --- Планування ---
export interface Depot {
  address: string;
  latitude: number;
  longitude: number;
}

export interface PlanStop {
  id: number;
  sequence: number;
  orderId: number;
  customerName: string;
  customerPhone: string;
  addressText: string;
  latitude: number;
  longitude: number;
  plannedArrival: string | null; // київський час без поясу: 2026-12-06T11:37:00
  serviceMinutes: number;
  needsLift: boolean;
  noPowerWarning: boolean;
  windowFrom: string | null;
  windowTo: string | null;
  weightKg: number;
  floor: number;
  statusCode: string | null; // Planned, Arrived (кур'єр на місці), Delivered, Failed
  actualArrival: string | null;
  waitMinutes: number; // чекає на місці: початок вікна клієнта або ввімкнення світла
  reloadBefore: boolean; // перед зупинкою — заїзд на склад за новою партією
  manualNote: string | null; // «вручну» / «вручну, всупереч правилу: …»
}

export interface PlanRoute {
  id: number;
  courierId: number;
  courierName: string;
  vehicleName: string;
  capacityKg: number;
  capacitySeats: number;
  loadKg: number;
  loadSeats: number;
  loadPercent: number;
  plannedStart: string | null;
  plannedEnd: string | null;
  plannedKm: number | null;
  shiftStart: string; // зміна кур'єра в цей день, «12:00:00»
  shiftEnd: string;
  shiftUsagePercent: number; // робочий час (без очікування) / тривалість зміни
  waitMinutes: number;
  trips: number; // скільки рейсів зі складу
  actualStart: string | null; // факт від кур'єра; actualEnd не null — маршрут завершено
  actualEnd: string | null;
  lastPosition: CourierPosition | null;
  dropNote: string | null;          // «вибув о 12:30: зламалась машина» // остання позиція кур'єра за день
  stops: PlanStop[];
}

export interface PlanExplanation {
  id: number;
  kind: string;
  text: string;
  routeStopId: number | null;
  orderId: number | null;
  courierId: number | null;
}

// Рівномірність: середнє завантаження змін, розкид (найбільше − найменше) і ціна вирівнювання в км.
export interface PlanBalance {
  averagePercent: number;
  spreadPercent: number;
  economyKm: number | null; // план «мінімум км» до вирівнювання
  economySpreadPercent: number | null;
  priceKm: number | null;
  warning: string | null; // чому розкид більший за 20 %
}

// Кур'єр на зміні без маршруту.
export interface IdleCourier {
  courierId: number;
  courierName: string;
  vehicleName: string;
  capacityKg: number;
  capacitySeats: number;
  shiftStart: string;
  shiftEnd: string;
  reason: string;
  canServe: boolean;
}

export interface RoutePlan {
  id: number;
  status: 'Draft' | 'Dispatched' | 'Completed';
  createdAt: string;
  naiveKm: number | null;
  optimizedKm: number | null;
  naiveMinutes: number | null;
  optimizedMinutes: number | null;
  savedKmPercent: number | null;
  savedFuelUah: number | null;  // економія пального, ₴
  savingNote: string | null; // чому план довший за «наївний», скільки км додали ручні зміни
  undoAction: string | null; // остання ручна дія, яку можна скасувати
  balance: PlanBalance;
  routes: PlanRoute[];
  idleCouriers: IdleCourier[];
  unplacedOrderIds: number[];
  explanations: PlanExplanation[];
  canRecall: boolean;        // відправлений план можна повернути в чернетку: жоден кур'єр ще не почав маршрут
}

export interface RoadEventMarker {
  id: number;
  typeName: string;
  locationText: string;
  severity: 'Low' | 'Medium' | 'High';
  latitude: number;
  longitude: number;
  source: string;
}

export interface PlanningDay {
  date: string;
  depot: Depot;
  orders: OrderListItem[];
  plan: RoutePlan | null;
  roadEvents: RoadEventMarker[];
  power: OrderPower[];   // лише замовлення, де потрібен ліфт, є відключення або графік невідомий
  light: OutageStatus;
  decisions: ManualDecision[];
}

// Ручне рішення диспетчера щодо замовлення (зберігається і при перебудові плану).
export interface ManualDecision {
  orderId: number;
  forcedCourierId: number | null;
  ignoreLightRule: boolean;
  excludedFromPlan: boolean;
}

export interface PlanEditResult {
  message: string;
  day: PlanningDay;
}

// Куди можна поставити замовлення чернетки, а куди — ні і чому.
export interface CourierOption {
  courierId: number;
  courierName: string;
  fits: boolean;
  text: string; // «приїде о 11:51, +14,7 км» або причина, чому не стає
}

export interface OrderOptions {
  orderId: number;
  couriers: CourierOption[];
  earlierBlocked: string | null; // чому не можна посунути на одну позицію раніше / пізніше
  laterBlocked: string | null;
  onFoot: string | null; // нерозміщене: що буде, якщо ігнорувати правило світла
  hintFrom: string | null;
  hintTo: string | null;
  windowHint: string | null; // «якщо вікно 11:00–13:00 — вміститься, повезе …»
  tomorrow: string | null; // «завтра світло буде 08:00–12:00»
}

// «Потрібен ліфт» і графік відключень будинку на дату ("08:00–12:00").
export interface OrderPower {
  orderId: number;
  needsLift: boolean;
  outages: string[];
  isUnknown: boolean;   // графіка немає — правило ліфта не застосовано
}

// Чи актуальні графіки світла на день (банер над картою).
export interface OutageStatus {
  total: number;
  fresh: number;
  outdated: number;
  unknown: number;
  checkedAt: string | null;
  canRefresh: boolean;
}

export interface RouteLine {
  points: [number, number][];
  isRoad: boolean;
}

// «Хто працює» на дату (isCustom = false — діє типова зміна кур'єра).
export interface CourierShift {
  courierId: number;
  courierName: string;
  isWorking: boolean;
  startTime: string; // «09:00:00»
  endTime: string;
  vehicleId: number | null;
  isCustom: boolean;
}

// --- Налаштування бізнесу ---
export interface BusinessSettings {
  name: string;
  depotAddress: string;
  liftFloorThreshold: number;
  liftWeightThresholdKg: number;
  balancePriority: number; // 0 — менше км … 100 — максимально рівномірно
  ratePerKm: number;
  ratePerDelivery: number;
  ratePerHour: number;
  ratePerFloorOnFoot: number;   // надбавка за поверх, якщо несли пішки через відключення світла
  fuelPricePerLiter: number;  // ціна пального для звіту «Економія»
  autoConfirmRoadEvents: boolean;
  autoConfirmMinConfidence: number; // 0…1
}

// ---------- Дорожні події і Telegram (частина C) ----------

export type RoadEventStatus = 'New' | 'Confirmed' | 'Rejected' | 'Finished';
export type Severity = 'Low' | 'Medium' | 'High';

// Часи — UTC з суфіксом Z (dayjs показує місцевий, тобто київський час).
export interface RoadEvent {
  id: number;
  typeCode: string;
  typeName: string;
  locationText: string;
  keyLocationId: number | null;
  keyLocationName: string | null;
  latitude: number | null;
  longitude: number | null;
  direction: string | null;
  severity: Severity;
  startsAt: string;
  endsAt: string | null;
  status: RoadEventStatus;
  advice: string | null;
  aiConfidence: number | null;
  autoConfirmed: boolean;
  channelUsername: string | null;   // null — введено вручну
  postUrl: string | null;
  postText: string | null;
  moderatedBy: string | null;
  createdAt: string;
}

export interface KeyLocation {
  id: number;
  name: string;
  kind: string;
  latitude: number;
  longitude: number;
}

export interface RoadEventLookups {
  types: { code: string; name: string }[];
  keyLocations: KeyLocation[];
}

export interface PostProcessing {
  channelUsername: string;
  messageId: number;
  url: string;
  status: string;
  note: string | null;
  roadEventId: number | null;
  isDuplicate: boolean;
}

export interface TelegramPollResult {
  channelsRead: number;
  newPosts: number;
  skipped: number;
  eventsCreated: number;
  duplicates: number;
  irrelevant: number;
  failed: number;
  errors: string[];
  posts: PostProcessing[];
  recent: PostProcessing[];   // прочитані фоновим сервісом за останні 10 хв
}

// Блок «Парсер Telegram»: канал за останні 24 год.
export interface TelegramChannelStats {
  id: number;
  username: string;
  title: string | null;
  lastCheckedAt: string | null;
  lastError: string | null;
  posts: number;
  skipped: number;
  irrelevant: number;
  events: number;
  duplicates: number;
  failed: number;
}

export interface TestPostResult {
  post: PostProcessing;
  event: RoadEvent | null;
}

export interface TelegramChannel {
  id: number;
  username: string;
  title: string | null;
  isActive: boolean;
  useKeywordFilter: boolean;
  lastMessageId: number | null;
  lastCheckedAt: string | null;
  lastError: string | null;
  postCount: number;
  eventCount: number;
}

export interface TelegramPost {
  id: number;
  messageId: number;
  text: string;
  postedAt: string;
  url: string;
  status: string;
  statusNote: string | null;
  roadEventId: number | null;
}

// ---------- Графіки відключень (частина D) ----------

// Звідки графік: YASNO, файл outage-data-ua (фактичний або тижневий шаблон), портал ДТЕК, вручну, демо.
export type OutageSource = 'Yasno' | 'OutageDataUa' | 'OutageDataUaPreset' | 'Dtek' | 'Manual' | 'Demo';

export interface OutageRange {
  id: number;
  from: string;   // "08:00:00"
  to: string;
  source: OutageSource;
  fetchedAt: string;
}

export interface OutageAddress {
  addressId: number;
  addressText: string;
  floors: number | null;
  hasLift: boolean;
  orderIds: number[];
  outages: OutageRange[];
  checkedAt: string | null;
  checkError: string | null;    // не null — «не оновлено»
  source: OutageSource | null;  // звідки взято графік при останньому успішному оновленні
  group: string | null;         // черга (група) відключень за YASNO, напр. «23.1»
  groupCheckedAt: string | null;
}

export interface OutageDay {
  date: string;
  provider: 'Yasno' | 'Dtek' | 'Manual' | 'Demo';
  providerNote: string;
  addresses: OutageAddress[];
}

export interface OutageRefreshResult {
  updated: number;
  fromCache: number;
  notUpdated: number;
  messages: string[];
  day: OutageDay;
}

// --- Застосунок кур'єра ---

// Позиція кур'єра (recordedAt — UTC).
export interface CourierPosition {
  latitude: number;
  longitude: number;
  recordedAt: string;
}

export type CourierStopStatus = 'Planned' | 'Arrived' | 'InDelivery' | 'Delivered' | 'Failed' | 'Cancelled';
export type FailReason = 'NotHome' | 'Refused' | 'NoAccess' | 'Other';

export interface AddressNote {
  id: number;
  text: string;
  courierName: string | null;
  createdAt: string;
}

export interface CourierStop {
  id: number;
  sequence: number;
  orderId: number;
  statusCode: CourierStopStatus;
  statusReason: string | null;
  addressId: number;
  addressText: string;
  entrance: string | null;
  floor: number;
  apartment: string | null;
  latitude: number;
  longitude: number;
  customerName: string;
  customerPhone: string | null; // лише для поточної і наступної зупинок
  windowFrom: string | null;
  windowTo: string | null;
  plannedArrival: string | null;
  actualArrival: string | null;
  weightKg: number;
  items: { productName: string; quantity: number }[];
  needsLift: boolean;
  noPowerWarning: boolean;
  comment: string | null;
  notes: AddressNote[];
}

export interface CourierPayout {
  km: number;
  hours: number;
  deliveries: number;
  failed: number;
  amount: number;
}

export interface CourierRoute {
  id: number;
  vehicleName: string;
  vehiclePlate: string | null;
  depot: Depot;
  plannedStart: string | null;
  plannedEnd: string | null;
  plannedKm: number | null;
  actualStart: string | null;
  actualEnd: string | null;
  payout: CourierPayout | null;
  stops: CourierStop[];
}

export interface CourierToday {
  date: string;
  courierName: string;
  shiftStart: string;
  shiftEnd: string;
  isWorking: boolean;
  route: CourierRoute | null;
}

// ---------- Звіти і виплати (етап 10) ----------

export type ReportKind = 'deliveries' | 'couriers' | 'savings' | 'impact' | 'payouts';

export interface DeliverySummary {
  total: number;
  delivered: number;
  failed: number;
  onTime: number;
  late: number;
  other: number;
}

export interface DeliveryRow {
  date: string;
  orderId: number;
  customerName: string;
  address: string;
  courierName: string | null;
  statusCode: string;
  statusName: string;
  failReason: string | null;
  windowFrom: string | null;
  windowTo: string | null;
  plannedArrival: string | null;
  actualArrival: string | null;
  isLate: boolean | null;
}

export interface DeliveriesReport {
  summary: DeliverySummary;
  failReasons: { reason: string; count: number }[];
  days: { date: string; onTime: number; late: number; failed: number }[];
  rows: DeliveryRow[];
}

export interface CourierReportRow {
  courierId: number | null;
  courierName: string;
  routes: number;
  km: number;
  hours: number;
  deliveries: number;
  failed: number;
  payout: number;
  shiftUsagePercent: number;
}

export interface CouriersReport {
  rows: CourierReportRow[];
  total: CourierReportRow;
}

export interface SavingsRow {
  date: string | null;
  naiveKm: number;
  optimizedKm: number;
  savedKm: number;
  savedPercent: number | null;
  naiveHours: number;
  optimizedHours: number;
  savedHours: number;
  savedFuelLiters: number;
  savedFuelUah: number;
}

export interface SavingsReport {
  rows: SavingsRow[];
  total: SavingsRow;
  fuelPricePerLiter: number;
}

export interface ImpactRow {
  date: string | null;
  movedByOutage: number;
  notPlacedByOutage: number;
  routesChangedByEvents: number;
  roadEvents: number;
}

export interface ImpactReport {
  rows: ImpactRow[];
  total: ImpactRow;
}

export interface PayoutRow {
  id: number;
  date: string;
  courierId: number;
  courierName: string;
  km: number;
  deliveries: number;
  hours: number;
  floorsOnFoot: number;
  amount: number;
  isPaid: boolean;
  paidAt: string | null;
}

// Результат «Виплатити все».
export interface PayoutsPaid {
  count: number;
  amount: number;
}

export interface PayoutCourierTotal {
  courierId: number;
  courierName: string;
  routes: number;
  amount: number;
  paid: number;
  unpaid: number;
}

export interface PayoutsReport {
  rows: PayoutRow[];
  totals: PayoutCourierTotal[];
  totalAmount: number;
  unpaidAmount: number;
}

// --- Етап 11: перепланування, повторні спроби, регулярні замовлення, сповіщення ---

// Невдала доставка, де вичерпано повторні спроби — «потребує уваги диспетчера».
export interface AttentionOrder {
  id: number;
  deliveryDate: string;
  customerId: number;
  customerName: string;
  customerPhone: string;
  customerAddressId: number;
  addressText: string;
  windowFrom: string | null;
  windowTo: string | null;
  dispatcherNote: string | null;
  attemptsCount: number;          // скільки разів намагались доставити
  attempts: DeliveryAttempt[];    // спроби, про які є записи (від першої до останньої)
}

export interface DeliveryAttempt {
  number: number;
  orderId: number;
  date: string;
  courierName: string | null;
  reason: string;
  details: string | null;         // коментар кур'єра
}

export type RecurringFrequency = 'Weekly' | 'EveryNDays' | 'WeekDays';

export interface RecurringOrderItem {
  productId: number;
  productName: string;
  quantity: number;
}

export interface RecurringOrder {
  id: number;
  customerId: number;
  customerName: string;
  customerAddressId: number;
  addressText: string;
  frequency: RecurringFrequency;
  intervalDays: number | null;
  weekDays: number[];          // 1 — пн … 7 — нд
  startDate: string;
  windowFrom: string | null;
  windowTo: string | null;
  comment: string | null;
  isActive: boolean;
  lastGeneratedDate: string | null;
  nextDate: string | null;
  scheduleText: string;        // «пн, ср, пт», «щотижня (ср)», «кожні 10 дн.»
  ordersCount: number;
  items: RecurringOrderItem[];
}

export interface RecurringGenerateResult {
  date: string;
  created: number;
  alreadyExisted: number;
  customers: string[];
}

// Відповідь на збереження шаблону: що одразу створено на сьогодні / завтра, а що вже було.
export interface RecurringSaved {
  template: RecurringOrder;
  createdDates: string[];
  existingDates: string[];
}

export interface RecurringTomorrow {
  date: string;
  created: number;
  createdAt: string | null;
  pending: number;   // ще створяться о 18:00
}

// Посилання на Telegram-бота для картки клієнта (QR — data:image/png;base64,…).
export interface TelegramLink {
  url: string;
  qrDataUrl: string;
  isLinked: boolean;
  botConfigured: boolean;      // false — демо-режим: сповіщення лише в журналі
}

export interface NotificationLogRow {
  id: number;
  sentAt: string;
  orderId: number;
  deliveryDate: string;
  customerName: string;
  channel: string;
  text: string;
}

export interface NotificationLog {
  date: string;
  channel: string;
  botConfigured: boolean;
  stopsTotal: number;
  stopsNotified: number;
  linkedCustomers: number;
  rows: NotificationLogRow[];
}

// Публічна сторінка замовлення /t/{токен}.
export interface Tracking {
  orderId: number;
  businessName: string;
  businessPhone: string | null;
  deliveryDate: string;
  statusCode: string;
  statusName: string;
  courierName: string | null;
  etaFrom: string | null;
  etaTo: string | null;
  stopsBefore: number | null;
  deliveredAt: string | null;
  nextAttemptDate: string | null;
}
