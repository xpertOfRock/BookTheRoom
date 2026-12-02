import PropertyCard from "../ui/PropertyCard";

function ApartmentCard({ id, name, preview, address, userScore, createdAt, price }) {
  // Old records have the default DateTime (0001-01-01): don't show "Listed Jan 1, 1".
  // The UI is in English, so dates are too (the browser locale gave "22 мая 2025 г.").
  const date = createdAt ? new Date(createdAt) : null;
  const listedOn =
    date && date.getFullYear() > 2000
      ? `Listed ${date.toLocaleDateString("en-US", { year: "numeric", month: "short", day: "numeric" })}`
      : undefined;

  return (
    <PropertyCard
      to={`/apartments/${id}`}
      image={preview}
      title={name}
      location={address}
      userScore={userScore}
      price={price}
      meta={listedOn}
    />
  );
}

export default ApartmentCard;
