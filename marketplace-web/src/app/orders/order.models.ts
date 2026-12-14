export interface OrderLine { productId: string; productName: string; unitPrice: number; quantity: number; lineTotal: number; }
export interface ShopOrder { id: string; sellerId: string; shopName: string; status: string; subtotal: number; shippedAt: string | null; lines: OrderLine[]; }
export interface Order { id: string; orderNumber: string; createdAt: string; total: number; status: string; shops: ShopOrder[]; }
export interface OrderSummary { id: string; orderNumber: string; createdAt: string; total: number; status: string; itemCount: number; shopCount: number; }
export interface IncomingOrder {
  id: string; orderId: string; orderNumber: string; createdAt: string; customerEmail: string;
  status: string; subtotal: number; shippedAt: string | null; lines: OrderLine[];
}
