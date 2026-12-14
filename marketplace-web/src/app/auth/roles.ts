/** Must match Marketplace.Domain.Users.Roles on the API. */
export const Roles = {
  Customer: 'Customer',
  Seller: 'Seller',
  Admin: 'Admin'
} as const;

export type Role = (typeof Roles)[keyof typeof Roles];
