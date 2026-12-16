export type CustomerType = 'individual' | 'organization'

export type CustomerSortBy =
  | 'name'
  | 'total_activities'
  | 'total_events'
  | 'total_bookings'
  | 'total_recurring_rules'
  | 'last_activity_at'
  | 'created_at'
  | 'total_paid_amount'

export type SortDirection = 'asc' | 'desc'

export interface CustomerSummaryDto {
  id: string
  customerType: CustomerType
  name: string
  documentNumber?: string | null
  phone: string
  email?: string | null
  notes?: string | null
  isActive: boolean
  totalBookings: number
  totalRecurringRules: number
  totalEvents: number
  totalActivities: number
  totalPaidAmount: number
  lastActivityAt?: string | null
  createdAt: string
  updatedAt: string
}

export interface PagedCustomersResponse {
  items: CustomerSummaryDto[]
  totalCount: number
  page: number
  pageSize: number
}

export interface CustomerDetailResponse {
  id: string
  complexId: string
  customerType: CustomerType
  name: string
  documentNumber?: string | null
  phone: string
  email?: string | null
  notes?: string | null
  isActive: boolean
  totalBookings: number
  totalRecurringRules: number
  totalEvents: number
  totalActivities: number
  totalPaidAmount: number
  lastActivityAt?: string | null
  createdAt: string
  updatedAt: string
}

export type CustomerActivityType = 'booking' | 'event' | 'recurring_rule'

export interface CustomerHistoryItemDto {
  id: string
  activityType: CustomerActivityType
  title: string
  status: string
  startTimeUtc?: string | null
  endTimeUtc?: string | null
  courtSummary?: string | null
  amount: number
  paidAmount: number
  notes?: string | null
  sortTimestampUtc: string
  dayOfWeek?: number | null
  recurringStartTime?: string | null
  recurringEndTime?: string | null
}

export interface CustomerHistoryResponse {
  customerId: string
  items: CustomerHistoryItemDto[]
}

export interface CreateCustomerRequest {
  customerType: CustomerType
  name: string
  documentNumber?: string | null
  phone: string
  email?: string | null
  notes?: string | null
}

export interface UpdateCustomerRequest {
  customerType: CustomerType
  name: string
  documentNumber?: string | null
  phone: string
  email?: string | null
  notes?: string | null
}

export interface CustomerListFilters {
  query?: string
  customerType?: CustomerType | ''
  isActive?: boolean | null
  page?: number
  pageSize?: number
  sortBy?: CustomerSortBy
  sortDir?: SortDirection
}
