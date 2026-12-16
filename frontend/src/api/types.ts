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
  defaultShiftStart: string;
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
  source: string;
  retryNumber: number;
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
  trackingToken: string | null;
  retryNumber: number;
}

export interface OrderStatusHistory {
  statusCode: string;
  statusName: string;
  changedAt: string;
  changedBy: string | null;
  reason: string | null;
}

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
  plannedArrival: string | null;
  serviceMinutes: number;
  needsLift: boolean;
  noPowerWarning: boolean;
  windowFrom: string | null;
  windowTo: string | null;
  weightKg: number;
  floor: number;
  statusCode: string | null;
  actualArrival: string | null;
  waitMinutes: number;
  reloadBefore: boolean;
  manualNote: string | null;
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
  shiftStart: string;
  shiftEnd: string;
  shiftUsagePercent: number;
  waitMinutes: number;
  trips: number;
  actualStart: string | null;
  actualEnd: string | null;
  lastPosition: CourierPosition | null;
  dropNote: string | null;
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

export interface PlanBalance {
  averagePercent: number;
  spreadPercent: number;
  economyKm: number | null;
  economySpreadPercent: number | null;
  priceKm: number | null;
  warning: string | null;
}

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
  savedFuelUah: number | null;
  savingNote: string | null;
  undoAction: string | null;
  balance: PlanBalance;
  routes: PlanRoute[];
  idleCouriers: IdleCourier[];
  unplacedOrderIds: number[];
  explanations: PlanExplanation[];
  canRecall: boolean;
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
  power: OrderPower[];
  light: OutageStatus;
  decisions: ManualDecision[];
}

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

export interface CourierOption {
  courierId: number;
  courierName: string;
  fits: boolean;
  text: string;
}

export interface OrderOptions {
  orderId: number;
  couriers: CourierOption[];
  earlierBlocked: string | null;
  laterBlocked: string | null;
  onFoot: string | null;
  hintFrom: string | null;
  hintTo: string | null;
  windowHint: string | null;
  tomorrow: string | null;
}

export interface OrderPower {
  orderId: number;
  needsLift: boolean;
  outages: string[];
  isUnknown: boolean;
}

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

export interface CourierShift {
  courierId: number;
  courierName: string;
  isWorking: boolean;
  startTime: string;
  endTime: string;
  vehicleId: number | null;
  isCustom: boolean;
}

export interface BusinessSettings {
  name: string;
  depotAddress: string;
  liftFloorThreshold: number;
  liftWeightThresholdKg: number;
  balancePriority: number;
  ratePerKm: number;
  ratePerDelivery: number;
  ratePerHour: number;
  ratePerFloorOnFoot: number;
  fuelPricePerLiter: number;
  autoConfirmRoadEvents: boolean;
  autoConfirmMinConfidence: number;
}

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
  channelUsername: string | null;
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
  recent: PostProcessing[];
}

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

export type OutageSource = 'Yasno' | 'OutageDataUa' | 'OutageDataUaPreset' | 'Dtek' | 'Manual' | 'Demo';

export interface OutageRange {
  id: number;
  from: string;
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
  checkError: string | null;
  source: OutageSource | null;
  group: string | null;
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
  customerPhone: string | null;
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
  attemptsCount: number;
  attempts: DeliveryAttempt[];
}

export interface DeliveryAttempt {
  number: number;
  orderId: number;
  date: string;
  courierName: string | null;
  reason: string;
  details: string | null;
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
  weekDays: number[];
  startDate: string;
  windowFrom: string | null;
  windowTo: string | null;
  comment: string | null;
  isActive: boolean;
  lastGeneratedDate: string | null;
  nextDate: string | null;
  scheduleText: string;
  ordersCount: number;
  items: RecurringOrderItem[];
}

export interface RecurringGenerateResult {
  date: string;
  created: number;
  alreadyExisted: number;
  customers: string[];
}

export interface RecurringSaved {
  template: RecurringOrder;
  createdDates: string[];
  existingDates: string[];
}

export interface RecurringTomorrow {
  date: string;
  created: number;
  createdAt: string | null;
  pending: number;
}

export interface TelegramLink {
  url: string;
  qrDataUrl: string;
  isLinked: boolean;
  botConfigured: boolean;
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
