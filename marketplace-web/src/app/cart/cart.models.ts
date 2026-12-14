export interface CartLine {
  productId: string;
  productName: string;
  sellerId: string;
  shopName: string;
  unitPrice: number;
  quantity: number;
  stockQuantity: number;
  available: boolean;
  lineTotal: number;
  problem: string | null;
}

export interface Cart { lines: CartLine[]; itemCount: number; total: number; canCheckout: boolean; }

export const MaxCartQuantity = 20;
