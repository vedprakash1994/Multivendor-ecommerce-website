export interface SellerProduct {
  id: string;
  categoryId: string;
  name: string;
  description: string;
  price: number;
  stockQuantity: number;
  isActive: boolean;
}

export interface SellerProductRequest {
  categoryId: string;
  name: string;
  description: string;
  price: number;
  stockQuantity: number;
}

/** Limits shared with Marketplace.Domain.Products.Product. */
export const ProductLimits = { nameMin: 2, nameMax: 200, descriptionMax: 2000, priceMin: 0.01, priceMax: 1_000_000, stockMax: 100_000 } as const;

export type AiTone = 'warm' | 'professional' | 'playful';
export interface DescriptionSuggestionRequest { productName: string; categoryId: string; notes: string; tone: AiTone; }
export interface DescriptionSuggestion { description: string; highlights: string[]; }
