export interface Product {
  id: string;
  sellerId: string;
  shopName: string;
  categoryId: string;
  categoryName: string;
  name: string;
  description: string;
  price: number;
  stockQuantity: number;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export type CatalogSort = 'name' | 'price_asc' | 'price_desc' | 'newest';

export interface CatalogQuery {
  search?: string;
  categoryId?: string;
  minPrice?: number;
  maxPrice?: number;
  inStock?: boolean;
  sort?: CatalogSort;
  page?: number;
  pageSize?: number;
}

export interface SearchInterpretation {
  keywords: string | null;
  categoryId: string | null;
  categoryName: string | null;
  minPrice: number | null;
  maxPrice: number | null;
  inStockOnly: boolean;
  sort: CatalogSort;
}

export interface AiSearchResult {
  query: string;
  aiUsed: boolean;
  interpretation: SearchInterpretation;
  notes: string[];
  results: PagedResult<Product>;
}
