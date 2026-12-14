export type SellerStatus = 'Pending' | 'Approved' | 'Rejected';

export interface SellerApplication {
  id: string;
  userId: string;
  email: string;
  shopName: string;
  description: string;
  status: SellerStatus;
  rejectionReason: string | null;
  appliedAt: string;
  reviewedAt: string | null;
}

export interface SellerApplicationRequest {
  shopName: string;
  description: string;
}

/** Limits shared with Marketplace.Domain.Sellers.Seller. */
export const SellerLimits = { shopNameMin: 3, shopNameMax: 100, descriptionMax: 1000, rejectionReasonMax: 500 } as const;
